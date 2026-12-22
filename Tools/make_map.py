"""Builds the seaside restaurant from its floor plan, plus the furniture that stands in it.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_map.py -- <fbx_dir>

Plan coordinates are pixels of the 1920 x 1080 drawing; P() turns them into metres.
X is right on the drawing, Y is up, Z is height. Objects called *_Deco get no collider in Unity.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.geometry import tessellate_polygon

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from surfaces import dress  # noqa: E402

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
random.seed(11)
rnd = random.Random(47)       # for what was added later, so that everything else stays as it was

S = 0.0225          # metres per pixel of the drawing
WALL, DOOR = 3.0, 2.25
COLORS = {
    "White": "F7F3E8", "Black": "2A2A33", "Red": "E5484D", "DarkRed": "8E2F2C", "Yellow": "FFC62E", "Blue": "2F5FA8",
    "BlueDark": "264E8C", "Teal": "2BB3A3", "Orange": "F0622D", "Wood": "C9803F", "WoodDark": "8A5530", "Pine": "D08A45",
    "PineDark": "A9672F", "Metal": "B4BDC6", "MetalDark": "5B6570", "Leaf": "5FAE52", "LeafDark": "3F8C46", "Hedge": "4C9440",
    "Plaster": "E8C08E", "Rose": "EBA99B", "Lemon": "F3DC9A", "Shutter": "3F7F6B", "Plum": "8A4A5E", "PlasterIn": "F1E6D2", "Stone1": "E6C88F", "Stone2": "D9B374", "Stone3": "F0DCAE", "Mortar": "A7A49C",
    "Granite": "8F8C8A", "Tile1": "C8603C", "Tile2": "B65233", "Floor": "BDB7AB", "Grout": "A39D92", "KitchenFloor": "D9DEE0",
    "Asphalt": "6C6E73", "Line": "EDEBE2", "Gravel": "D8C7A0", "Pebble": "BFAE8A", "Sand": "F6DC9E", "WetSand": "CBAA72",
    "Grass": "8CBF5A", "Lawn": "79B552", "Paving": "CFC6B4", "Sea": "2FA9BD", "Foam": "EAF6F3", "Glass": "BFE3EA",
    "Cushion": "C8323C", "BottleG": "3D7A45", "BottleB": "6B3A22", "Pink": "FF7FA8", "Bun": "E39A45", "Car": "3E7BD6",
    "Brick1": "B9694A", "Brick2": "A65A40", "Brick3": "C67C58", "Blade1": "7FB84E", "Blade2": "68A544", "Blade3": "9CC861", "Petal": "FFF8EC", "PetalY": "FFD24A", "PetalP": "F79ABB", "PetalB": "9FA8F0",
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


def P(x, y):
    return Vector(((x - 960) * S, (540 - y) * S))


def PS(points):
    return [P(*p) for p in points]


class Shape:
    """Collects closed solids into one mesh."""

    def __init__(self):
        self.v, self.f, self.c, self.T, self.uv = [], [], [], Matrix(), None

    def add(self, verts, faces, color):
        n = len(self.v)
        self.v += [self.T @ Vector(v) for v in verts]
        self.f += [[i + n for i in f] for f in faces]
        self.c += color if isinstance(color, list) else [color] * len(faces)

    def box(self, c, s, color, rot=(0, 0, 0)):
        m = Matrix.Translation(Vector(c))
        for axis, a in zip("ZYX", reversed(rot)):
            m = m @ Matrix.Rotation(math.radians(a), 4, axis)
        x, y, z = s[0] / 2, s[1] / 2, s[2] / 2
        v = [m @ Vector(p) for p in ((-x, -y, -z), (x, -y, -z), (x, y, -z), (-x, y, -z), (-x, -y, z), (x, -y, z), (x, y, z), (-x, y, z))]
        self.add(v, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], color)

    def cyl(self, c, r, h, color, r2=None, n=8, rot=(0, 0, 0)):
        m = Matrix.Translation(Vector(c))
        for axis, a in zip("ZYX", reversed(rot)):
            m = m @ Matrix.Rotation(math.radians(a), 4, axis)
        r2 = r if r2 is None else r2
        n = n * 2 if 4 < n < 13 else n
        ring = [(math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n)) for i in range(n)]
        v = [m @ Vector((a * r, b * r, -h / 2)) for a, b in ring] + [m @ Vector((a * r2, b * r2, h / 2)) for a, b in ring]
        self.add(v, [tuple(reversed(range(n))), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], color)

    def ball(self, c, r, color, scale=(1, 1, 1), sub=1, rough=0):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
        v = [Vector(c) + Vector([p * s * random.uniform(1 - rough, 1 + rough) for p, s in zip(q.co, scale)]) for q in bm.verts]
        bm.verts.ensure_lookup_table()
        self.add(v, [[q.index for q in f.verts] for f in bm.faces], color)
        bm.free()

    def prism(self, outline, z0, z1, color, side=None):
        """outline: 2D points in any winding, may be concave. z1 may be a list with one height per point."""
        tops = z1 if isinstance(z1, list) else [z1] * len(outline)
        pts = [Vector((p[0], p[1])) for p in outline]
        if sum(a.x * b.y - b.x * a.y for a, b in zip(pts, pts[1:] + pts[:1])) < 0:
            pts.reverse()
            tops = tops[::-1]
        n = len(pts)
        caps = []
        for t in tessellate_polygon([[p.to_3d() for p in pts]]):
            a, b, c = (pts[i] for i in t)
            area = (b - a).cross(c - a)
            if abs(area) > 1e-9:
                caps.append(tuple(t) if area > 0 else tuple(reversed(t)))
        v = [(p.x, p.y, z0) for p in pts] + [(p.x, p.y, z) for p, z in zip(pts, tops)]
        faces = [tuple(reversed(t)) for t in caps] + [tuple(i + n for i in t) for t in caps] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
        self.add(v, faces, [color] * (2 * len(caps)) + [side or color] * n)

    def wall(self, a, b, t, z0, z1, color, grow=True):
        d = (b - a).normalized()
        e = d * t / 2 if grow else Vector((0, 0))
        n = Vector((-d.y, d.x)) * t / 2
        self.prism([a - e - n, b + e - n, b + e + n, a - e + n], z0, z1, color)

    def text(self, words, size, color, depth=0.03):
        """Standing upright, read from the -Y side, centred on the origin."""
        curve = bpy.data.curves.new("t", "FONT")
        curve.body, curve.size, curve.extrude, curve.align_x, curve.align_y = words, size, depth / 2, "CENTER", "CENTER"
        curve.resolution_u = 2
        o = bpy.data.objects.new("t", curve)
        bpy.context.collection.objects.link(o)
        bpy.context.view_layer.update()
        me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        up = Matrix.Rotation(math.radians(90), 4, "X")
        self.add([up @ q.co for q in me.vertices], [list(f.vertices) for f in me.polygons], color)
        bpy.data.objects.remove(o)

    def stones(self, origin, u, v, w, h, cell=0.4):
        """Irregular flat stones over a rectangle; u x v points out of the wall."""
        origin, u, v = Vector(origin), Vector(u).normalized(), Vector(v).normalized()
        out = u.cross(v)
        rows = max(1, round(h / (cell * 0.72)))
        cols = max(1, round(w / cell))
        for r in range(rows):
            for c in range(cols + r % 2):
                cw, ch = w / cols, h / rows
                x0, x1 = max(0, (c - 0.5 * (r % 2)) * cw), min(w, (c + 1 - 0.5 * (r % 2)) * cw)
                if x1 - x0 < 0.1:
                    continue
                g, j = 0.022, min(0.07, (x1 - x0) * 0.2)
                q = lambda: random.uniform(0, j)
                y0, y1 = r * ch + g, (r + 1) * ch - g
                x0, x1 = x0 + g, x1 - g
                ring = [(x0 + q(), y0), (x1 - q(), y0 + q() * 0.4), (x1, y0 + ch * 0.35 + q()), (x1 - q(), y1), (x0 + q(), y1 - q() * 0.4), (x0, y0 + ch * 0.4 + q())]
                pts = [origin + u * a + v * b for a, b in ring]
                top = [p + out * random.uniform(0.02, 0.035) for p in pts]
                self.add([p - out * 0.01 for p in pts] + top, [(5, 4, 3, 2, 1, 0), (6, 7, 8, 9, 10, 11)] + [(i, (i + 1) % 6, 6 + (i + 1) % 6, 6 + i) for i in range(6)],
                         random.choice(("Stone1", "Stone2", "Stone3")))


def smooth(points, steps=5):
    """Catmull-Rom through a closed loop of points."""
    n, out = len(points), []
    for i in range(n):
        a, b, c, d = (points[(i + k) % n] for k in (-1, 0, 1, 2))
        for k in range(steps):
            t = k / steps
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out


def offset(loop, d):
    """To the left of the direction of travel: positive is toward the middle of the island."""
    out, n = [], len(loop)
    for i, p in enumerate(loop):
        t = (loop[(i + 1) % n] - loop[i - 1]).normalized()
        out.append(p + Vector((-t.y, t.x)) * d)
    return out


def strip(shape, a, b, z0, z1, color):
    for i in range(len(a)):
        j = (i + 1) % len(a)
        shape.prism([a[i], a[j], b[j], b[i]], z0, z1, color)


def inside(p, loop):
    hit = False
    for a, b in zip(loop, loop[1:] + loop[:1]):
        if (a.y > p.y) != (b.y > p.y) and p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x:
            hit = not hit
    return hit


def foliage(shape, balls, voxel=0.09, keep=0.35, leaves=200, size=0.11):
    """One continuous leafy mass: the balls are melted together, then covered with small leaves."""
    bm = bmesh.new()
    for x, y, z, r in balls:
        made = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=r)["verts"]
        for q in made:
            q.co = q.co * random.uniform(0.9, 1.1) + Vector((x, y, z))
    me = bpy.data.meshes.new("f")
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("f", me)
    bpy.context.collection.objects.link(o)
    m = o.modifiers.new("melt", "REMESH")
    m.mode, m.voxel_size = "VOXEL", voxel
    m = o.modifiers.new("facets", "DECIMATE")
    m.ratio = keep
    bpy.context.view_layer.update()
    done = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    verts = [q.co.copy() for q in done.vertices]
    faces = [list(f.vertices) for f in done.polygons]
    info = [(f.center.copy(), f.normal.copy(), f.area) for f in done.polygons]
    bpy.data.objects.remove(o)

    def shade(n, lift=0.0):
        k = n.z + lift + random.uniform(-0.35, 0.35)
        return "Leaf" if k > 0.5 else "Hedge" if k > -0.15 else "LeafDark"

    shape.add(verts, faces, [shade(n) for _, n, _ in info])
    outer = [q for q in info if q[1].z > -0.45 and q[0].z > 0.05]
    for c, n, _ in random.choices(outer, [q[2] for q in outer], k=leaves):
        side = n.cross(Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-1, 1)))).normalized()
        up = n.cross(side)
        lean = (n * 0.8 + side * random.uniform(-.8, .8) + up * random.uniform(-.8, .8) + Vector((0, 0, 0.35))).normalized()
        c = c + side * random.uniform(-.5, .5) * voxel + up * random.uniform(-.5, .5) * voxel - n * size * 0.15
        w, l = size * random.uniform(.32, .45), size * random.uniform(.8, 1.35)
        shape.add([c - side * w, c + side * w, c + up * w * 1.2, c + lean * l], [(0, 1, 2), (0, 1, 3), (1, 2, 3), (2, 0, 3)], shade(n, 0.3))


def row_of_balls(l, w, h):
    """The inside of a hedge, along X."""
    out, n = [], max(2, int(l / 0.24))
    for i in range(n + 1):
        x = -l / 2 + w * 0.45 + i * (l - w * 0.9) / n
        for k, z in enumerate((w * 0.42, h * 0.52, h - w * 0.45)):
            out.append((x + random.uniform(-.05, .05), random.uniform(-.06, .06), z + random.uniform(-.07, .05), w / 2 * random.uniform(.84, 1.08) * (1, 1, .92)[k]))
    return out

def metres(me, own=None):
    """Coordinates for the painted surfaces: one unit is a metre, seen straight at each face. 'own' has one for every corner instead."""
    uv = me.uv_layers.new(name="UVMap").data
    for p in me.polygons:
        n = p.normal
        for l, i in zip(p.loop_indices, p.vertices):
            q = -me.vertices[i].co.x, -me.vertices[i].co.y, me.vertices[i].co.z
            uv[l].uv = own[i] if own else (q[0], q[1]) if abs(n.z) > .6 else (q[0], q[2]) if abs(n.y) > abs(n.x) else (q[1], q[2])


# what is dressed in worn surfaces, and which of its colours are not
WORN = {n: () for n in "DiningTable Chair BottleFridge ColaFridge HappyHour Gumball Keg CoffeeMachine Fan SteelFridge Sink WorkTable Rack Hood LampPost GardenWall".split()}
WORN.update(Building=("Plaster", "PlasterIn"), Terrace=("Blue", "BlueDark", "PlasterIn"), Roof=("PlasterIn",), Planter=("Red", "White"))


def export(name, solid=None, deco=None, door=None):
    objs = []
    for shape, suffix in ((solid, ""), (deco, "_Deco"), (door, "_Door")):
        if not shape or not shape.f:
            continue
        used = list(dict.fromkeys(shape.c))
        me = bpy.data.meshes.new(name + suffix)
        turn = Matrix.Rotation(math.pi, 4, "Z")     # Unity's +Z is -Y here
        me.from_pydata([turn @ v for v in shape.v], [], shape.f)
        for c in used:
            me.materials.append(mat(c))
        for poly, c in zip(me.polygons, shape.c):
            poly.material_index = used.index(c)
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        bm.to_mesh(me)
        bm.free()
        metres(me, shape.uv)
        o = bpy.data.objects.new(name + suffix, me)
        bpy.context.collection.objects.link(o)
        objs.append(o)
    if name in WORN:
        dress(objs, WORN[name], edge=.006, green=name not in ("Building", "Terrace", "Roof", "Planter"))
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", bake_anim=False)
    print(f"MODEL {name}: {sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)} tris")


# ================================================================ land
# The road is a ring. These pairs (beach side, house side) are the two lines of the drawing ...
ROAD = [((382, 0), (580, 0)), ((350, 130), (545, 160)), ((300, 260), (525, 230)), ((235, 400), (485, 330)), ((185, 500), (440, 460)), ((140, 600), (390, 570)),
        ((80, 690), (340, 665)), ((40, 735), (270, 745)), ((0, 755), (190, 820)), ((-60, 764), (95, 897)), ((-140, 800), (-5, 945))]
# ... and from where the drawing ends its middle goes on round the island: south, east, north and back
LOOP = [(-190, 975), (-270, 1110), (-285, 1260), (-220, 1400), (-80, 1520), (200, 1620), (650, 1700), (1150, 1730), (1650, 1700), (2130, 1580), (2480, 1350), (2700, 1020),
        (2800, 620), (2790, 200), (2680, -180), (2450, -490), (2110, -710), (1700, -820), (1280, -850), (930, -800), (690, -670), (560, -450), (510, -200)]
SHORE = [(20, -500), (-60, -150), (-230, 130), (-480, 330), (-640, 480), (-690, 680), (-640, 900), (-660, 1200), (-590, 1490), (-330, 1760), (80, 1930), (600, 2030), (1150, 2070),
         (1750, 2030), (2320, 1870), (2760, 1580), (3030, 1130), (3130, 620), (3110, 100), (2960, -400), (2650, -780), (2230, -1040), (1750, -1170), (1300, -1200), (930, -1180),
         (520, -1080), (200, -830)]
DOORS = [(885, -562), (1270, -577), (1720, -607), (2222, -427), (2527, 110), (2587, 520), (2527, 930), (270, 1462), (700, 1557), (1130, 1567), (1560, 1547), (1935, 1465)]


def ring():
    mids = [(Vector(a) + Vector(b)) / 2 for a, b in ROAD]
    chain = [mids[-1]] + [Vector(p) for p in LOOP] + [mids[0]]
    beach, house = [a for a, _ in ROAD], [b for _, b in ROAD]
    for p, q, r in zip(chain, chain[1:], chain[2:]):
        t = (r - p).normalized()
        n = Vector((t.y, -t.x)) * 98
        beach.append(q - n)
        house.append(q + n)
    return smooth(PS(beach)), smooth(PS(house))


def land():
    left, right = ring()
    shore = smooth(PS(SHORE))
    s, d = Shape(), Shape()
    s.prism(shore, -1.2, -0.03, "Sand")         # thin layers on top of each other, so there is no gap anywhere
    s.prism(left, -0.6, -0.015, "Asphalt")
    s.prism(right, -0.5, 0, "Grass")
    out = offset(shore, -4.5)
    for i in range(len(shore)):     # the beach slopes into the water
        j = (i + 1) % len(shore)
        s.prism([shore[i], shore[j], out[j], out[i]], -1.2, [-0.03, -0.03, -0.7, -0.7], "WetSand")
    # road markings
    strip(d, offset(left, 0.18), offset(left, 0.28), -0.03, -0.003, "Line")
    strip(d, offset(right, -0.18), offset(right, -0.28), -0.03, -0.003, "Line")
    mid = [(a + b) / 2 for a, b in zip(left, right)]
    run = 0
    for i in range(len(mid)):
        a, b = mid[i], mid[(i + 1) % len(mid)]
        n = max(1, round((b - a).length / 0.6))
        for k in range(n):
            if run % 4 < 2:
                d.wall(a.lerp(b, k / n), a.lerp(b, (k + 1) / n), 0.1, -0.03, -0.003, "Line", False)
            run += 1
    s.prism(PS([(560, 90), (585, 0), (650, -300), (843, -300), (843, 120), (850, 305), (500, 318), (525, 230)]), -0.1, 0.015, "Gravel")
    s.prism(PS([(345, 660), (395, 562), (470, 605), (466, 800), (222, 800)]), -0.1, 0.03, "Paving")
    for _ in range(150):
        x, y = random.uniform(660, 835), random.uniform(-290, 290)
        p = P(x, y)
        d.ball((p.x, p.y, 0.015), random.uniform(0.03, 0.07), "Pebble", (1, 1, 0.5))
    n = 0
    while n < 420:    # tufts of grass wherever nothing is built
        x, y = random.uniform(-250, 2750), random.uniform(-800, 1650)
        p = P(x, y)
        if not inside(p, right) or 440 < x < 1850 and 80 < y < 1170 or 540 < x < 850 and -310 < y < 320 or 200 < x < 480 and 540 < y < 820:
            continue
        if min((p - q).length for q in right) < 0.3:
            continue
        if any((p - P(*q)).length < 2.2 for q in DOORS):
            continue
        n += 1
        for k in range(3):
            [random.random() for _ in range(4)]         # grass() makes them now
    # floors
    s.prism(PS([(495, 312), (850, 305), (850, 343), (1612, 343), (1612, 630), (850, 630), (850, 1150), (448, 1150), (465, 790), (470, 612), (483, 340)]), -0.1, 0.06, "Floor")
    s.prism(PS([(843, 120), (1810, 118), (1828, 565), (1612, 575), (1612, 343), (850, 343)]), -0.1, 0.06, "KitchenFloor")
    s.prism(PS([(850, 630), (1614, 630), (1637, 1150), (850, 1150)]), -0.1, 0.03, "Lawn")
    # where one floor ends and the next begins: stone sills in the doorways, an edge toward the garden
    for a, b, t in ((P(925, 349), P(1003, 349), 0.42), (P(1600.5, 398), P(1604.5, 486), 0.42), (P(1080, 395), P(1080, 475), 0.36)):
        d.wall(a, b, t, 0.03, 0.068, "Granite", False)
    for k in range(34):
        a, b = P(852 + k * 22.4, 629), P(852 + (k + 1) * 22.4, 629)
        d.wall(a + Vector((0.012, 0)), b - Vector((0.012, 0)), 0.22, 0.0, 0.066 + rnd.uniform(0, .004), "Paving", False)
    for x0, y0, x1, y1 in ((1108, 650, 1108, 1120), (1342, 650, 1342, 1120)):     # stepping stones between the garden tables
        for k in range(13):
            p = P(x0, y0).lerp(P(x1, y1), k / 12)
            d.cyl((p.x + random.uniform(-.08, .08), p.y, 0.03), random.uniform(0.24, 0.31), 0.03, "Paving", n=7, rot=(0, 0, random.uniform(0, 90)))
    export("Land", s, d)
    grass(right)
    sea(shore)


def sea(shore):
    """Rings round the island. The coordinates are the distance from the beach and the height of the ground there (Sea.shader)."""
    d = Shape()
    d.uv = []
    loop = []
    for a, b in zip(shore, shore[1:] + shore[:1]):
        loop += [a, a.lerp(b, .5)]
    centre = sum(loop, Vector((0, 0))) / len(loop)
    away = (0, .35, .7, 1.05, 1.45, 1.95, 2.6, 3.4, 4.4, 5.6, 7, 8.7, 10.7, 13, 15.7, 19, 23, 28, 34, 42, 52, 66, 86, 115, 160, 220)
    near = {k: offset(loop, -k) for k in away if k <= 7}
    n, v = len(loop), []
    for k, r in enumerate(away):
        for i in range(n):
            p = near[r][i] if r <= 7 else near[7][i] + (near[7][i] - centre).normalized() * (r - 7)
            if 2 < r < 200:         # no two facets alike
                w = (away[k + 1] - away[k - 1]) * .13
                p = p + Vector((rnd.uniform(-w, w), rnd.uniform(-w, w)))
            v.append((p.x, p.y, -.15))
            d.uv.append((r, -.03 - min(r, 4.5) * .1489 - max(0, r - 4.5)))
    f = []
    for k in range(len(away) - 1):
        for i in range(n):
            a, b, c, e = k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i
            f += [(a, b, c), (a, c, e)] if (i + k) % 2 else [(a, b, e), (b, c, e)]
    d.add(v, f, "Sea")
    export("Sea", None, d)


def grass(right):
    """Blades and flowers: short in the garden, longer outside. They move in the wind (Sway.shader)."""
    d = every = Shape()
    paths = [(P(*door), min(right, key=lambda p: (p - P(*door)).length)) for door in DOORS]

    def on_path(p):
        for a, b in paths:
            u = b - a
            t = max(0, min(1, (p - a).dot(u) / u.length_squared))
            if (p - a - u * t).length < .95:
                return True
        return False

    def blade(x, y, z, h, color, w=.011):
        a, b = rnd.uniform(0, 6.28), rnd.uniform(0, 6.28)
        u, out, bend = Vector((math.cos(a), math.sin(a), 0)) * w, Vector((math.cos(b), math.sin(b), 0)), h * rnd.uniform(.15, .55)
        o = Vector((x, y, z - .01))
        m = o + out * bend * .35 + Vector((0, 0, h * .6))
        d.add([o - u, o + u, m + u * .7, m - u * .7, o + out * bend + Vector((0, 0, h))], [(0, 1, 2, 3), (3, 2, 4)], color)

    def tuft(p, z, tall, many):
        c = rnd.choice(("Blade1", "Blade1", "Blade2", "Blade3"))
        for _ in range(many):
            blade(p.x + rnd.gauss(0, .035), p.y + rnd.gauss(0, .035), z, tall * rnd.uniform(.6, 1.15), c if rnd.random() < .8 else "Blade2")

    def flower(p, z, h):
        c = rnd.choice(("Petal", "Petal", "Petal", "PetalY", "PetalP", "PetalB"))
        blade(p.x, p.y, z, h, "Blade2", .006)
        x, y = d.v[-1].x, d.v[-1].y
        r, tilt = rnd.uniform(.02, .032), (rnd.uniform(-.35, .35), rnd.uniform(-.35, .35))
        ring = []
        for k in range(10):
            a, q = k * math.pi / 5, r if k % 2 == 0 else r * .55
            ring.append((x + math.cos(a) * q, y + math.sin(a) * q, z + h - .008 + (math.cos(a) * tilt[0] + math.sin(a) * tilt[1]) * q))
        d.add(ring, [tuple(range(10))], c)
        d.cyl((x, y, z + h - .004), r * .34, .012, "PetalY" if c != "PetalY" else "Petal", r * .2, 5)

    lawn = PS([(850, 630), (1614, 630), (1637, 1150), (850, 1150)])
    stone = lambda x: abs(x - 1108) < 17 or abs(x - 1342) < 17
    made = 0
    while made < 1500:
        x, y = rnd.uniform(862, 1625), rnd.uniform(640, 1140)
        p = P(x, y)
        if not inside(p, lawn) or stone(x):
            continue
        made += 1
        tuft(p, .03, rnd.uniform(.045, .085), 5)
        if made % 11 == 0:
            flower(p + Vector((.06, .02)), .03, rnd.uniform(.06, .1))
    for x in (1091, 1125, 1325, 1359):          # thicker beside the stones, the fence and the walls
        for _ in range(70):
            tuft(P(x + rnd.gauss(0, 2), rnd.uniform(645, 1125)), .03, rnd.uniform(.07, .12), 5)
    for _ in range(170):
        tuft(P(858 + rnd.uniform(0, 4), rnd.uniform(800, 1145)), .03, rnd.uniform(.08, .16), 5)
        y = rnd.uniform(640, 1140)
        tuft(P(1614 + (y - 630) * .0442 - 12 - rnd.uniform(0, 4), y), .03, rnd.uniform(.08, .16), 5)
    made = 0
    while made < 4200:
        x, y = rnd.uniform(-250, 2750), rnd.uniform(-800, 1650)
        p = P(x, y)
        if not inside(p, right) or 440 < x < 1850 and 80 < y < 1170 or 540 < x < 850 and -310 < y < 320 or 200 < x < 480 and 540 < y < 820 or on_path(p):
            continue
        if min((p - q).length for q in right) < 0.3:
            continue
        made += 1
        d = Shape() if 925 < x < 1335 and 1195 < y < 1625 else every        # none inside the shop
        tuft(p, 0, rnd.uniform(.09, .19), 5)
        if made % 3 == 0:       # they like company
            for _ in range(3):
                tuft(p + Vector((rnd.gauss(0, .16), rnd.gauss(0, .16))), 0, rnd.uniform(.08, .2), 4)
        if made % 9 == 0:
            for _ in range(rnd.randint(1, 4)):
                flower(p + Vector((rnd.gauss(0, .2), rnd.gauss(0, .2))), 0, rnd.uniform(.1, .2))
    d = every
    for _ in range(420):         # along the kitchen's outer walls
        side = rnd.random()
        x, y = (rnd.uniform(850, 1815), 107 - rnd.uniform(0, 5)) if side < .6 else (1826 + rnd.uniform(0, 5), rnd.uniform(110, 560))
        tuft(P(x, y), 0, rnd.uniform(.1, .22), 5)
    # none inside the Tech Market, which stands where a pink house is: one walks in there
    c, a = P(1985, 1325), math.radians(170)
    def in_shop(i):
        q = d.v[i] - Vector((c.x, c.y, 0))
        return abs(q.x * math.cos(a) - q.y * math.sin(a)) < 4.05 and abs(q.x * math.sin(a) + q.y * math.cos(a)) < 3.6
    keep = [k for k, face in enumerate(d.f) if not any(in_shop(i) for i in face)]
    print("GRASS", len(d.f), "faces,", len(d.f) - len(keep), "taken out")
    used = {i: n for n, i in enumerate(sorted({i for k in keep for i in d.f[k]}))}
    d.v, d.f, d.c = [d.v[i] for i in used], [[used[i] for i in d.f[k]] for k in keep], [d.c[k] for k in keep]
    export("Grass", None, d)


# ================================================================ walls, bar, terrace
def stone_wall(s, d, a, b, t, z0, z1, ends=True):
    s.wall(a, b, t, z0, z1, "Mortar", False)
    u = (b - a).normalized()
    n = Vector((-u.y, u.x)) * t / 2
    length = (b - a).length
    d.stones((a - n).to_3d() + Vector((0, 0, z0)), u.to_3d(), (0, 0, 1), length, z1 - z0)
    d.stones((b + n).to_3d() + Vector((0, 0, z0)), (-u).to_3d(), (0, 0, 1), length, z1 - z0)
    if ends:
        d.stones((a + n).to_3d() + Vector((0, 0, z0)), (-n).to_3d(), (0, 0, 1), t, z1 - z0)
        d.stones((b - n).to_3d() + Vector((0, 0, z0)), n.to_3d(), (0, 0, 1), t, z1 - z0)


def doorway(s, a, b, t, color):
    s.wall(a, b, t, DOOR, WALL, color, False)
    u = (b - a).normalized()
    for p, k in ((a, 1), (b, -1)):
        q = p + u * 0.04 * k
        s.wall(q - u * 0.04, q + u * 0.04, t + 0.08, 0.05, DOOR, "White", False)
    s.wall(a, b, t + 0.08, DOOR - 0.08, DOOR + 0.04, "White", False)


WINDOWS, SILL, LINTEL, OPEN = (960, 1180, 1400, 1620), 1.47, 2.33, 1.36       # RestaurantBuilder puts the panes in


def windowed(s, d, a, b, t, color):
    """The kitchen's outer wall with real holes in it, and frames round them."""
    a, b = P(*a), P(*b)
    u = (b - a).normalized()
    a, b = a - u * t / 2, b + u * t / 2
    s.wall(a, b, t, 0, SILL, color, False)
    s.wall(a, b, t, LINTEL, WALL, color, False)
    at = lambda px: a + u * ((P(px, 0).x - a.x) / u.x)
    edges = [a] + [at(x) + u * k * OPEN / 2 for x in WINDOWS for k in (-1, 1)] + [b]
    for p, q in zip(edges[::2], edges[1::2]):
        s.wall(p, q, t, SILL, LINTEL, color, False)
    for x in WINDOWS:
        p = at(x)
        for k in (-1, 1):
            q = p + u * k * (OPEN / 2 - .01)
            d.wall(q - u * .035, q + u * .035, t + .06, SILL + .025, LINTEL - .025, "White", False)
        d.wall(p - u * (OPEN / 2 + .025), p + u * (OPEN / 2 + .025), t + .06, LINTEL - .025, LINTEL + .045, "White", False)
        d.wall(p - u * (OPEN / 2 + .07), p + u * (OPEN / 2 + .07), t + .16, SILL - .035, SILL + .025, "White", False)
        d.wall(p - u * .02, p + u * .02, .05, SILL + .025, LINTEL - .025, "White", False)
        for k in (-1, 1):
            d.wall(p + u * k * .02, p + u * k * (OPEN / 2 - .045), .04, 1.985, 2.015, "White", False)


def bricks(d, p, along, z, w, h):
    """A spot where the plaster is gone; 'along' runs so that the open side is on its left."""
    u = along.normalized()
    n = Vector((-u.y, u.x))
    out = []
    for k in range(11):
        a = k * 2 * math.pi / 11
        r = rnd.uniform(.86, 1.08)
        out.append((math.cos(a) * w / 2 * r, z + math.sin(a) * h / 2 * r))
    q = lambda x, y, o: tuple(p + u * x + n * o) + (max(.02, y),)
    d.add([q(x, y, -.01) for x, y in out] + [q(x, y, .006) for x, y in out], [tuple(range(10, -1, -1)), tuple(range(11, 22))] + [(i, (i + 1) % 11, 11 + (i + 1) % 11, 11 + i) for i in range(11)], "Mortar")
    bw, bh = .2, .07
    for r in range(-int(h / bh / 2) - 1, int(h / bh / 2) + 2):
        for c in range(-int(w / bw / 2) - 2, int(w / bw / 2) + 3):
            x, y = (c + (r % 2) * .5) * bw, z + r * bh
            if (x / (w / 2 - .05)) ** 2 + ((y - z) / (h / 2 - .02)) ** 2 > .8 or y < .05:
                continue
            e, g = rnd.uniform(.012, .02), .006
            v = [q(x + sx * (bw / 2 - g), y + sy * (bh / 2 - g), o) for o in (0, e) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            d.add(v, [(3, 2, 1, 0), (4, 5, 6, 7)] + [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)], rnd.choice(("Brick1", "Brick2", "Brick3")))


def building():
    s, d = Shape(), Shape()
    T, C = 0.3, "Plaster"
    w = lambda *q: s.wall(P(*q[:2]), P(*q[2:]), T, 0, WALL, C)
    windowed(s, d, (843, 120), (1810, 118), T, C); w(1810, 118, 1828, 565); w(1828, 565, 1612, 575)
    w(843, 120, 850, 305); w(850, 305, 852, 500)
    w(850, 350, 925, 350); doorway(s, P(925, 350), P(1003, 350), T, C); w(1003, 350, 1078, 347)
    w(1078, 347, 1390, 343); w(1390, 343, 1600, 343)
    w(1600, 343, 1600, 398); doorway(s, P(1600, 398), P(1604, 486), T, C); w(1604, 486, 1612, 575)
    # the bar
    w(1078, 347, 1080, 388); doorway(s, P(1080, 395), P(1080, 475), T, C)
    w(1394, 343, 1396, 496)
    y = 505
    for x0, x1 in ((1073, 1136), (1362, 1404)):
        stone_wall(s, d, P(x0, y), P(x1, y), 0.42, 0, WALL)
    s.wall(P(1080, 475), P(1080, 498), T, 0, WALL, C, False)
    stone_wall(s, d, P(1136, y), P(1362, y), 0.36, 0, 1.02, False)
    a, b = P(1130, y + 5), P(1368, y + 5)
    s.wall(a, b, 0.72, 1.02, 1.09, "Granite", False)
    s.wall(P(1136, y), P(1362, y), 0.34, 2.45, WALL, "Pine", False)
    s.wall(P(1132, y), P(1366, y), 0.5, 2.3, 2.62, "White", False)
    for k in range(4):
        d.wall(P(1136, y), P(1362, y), 0.06, 2.22 - k * 0.07, 2.28 - k * 0.07, "White", False)
    for i, c in enumerate(("Red", "Blue", "Yellow")):
        p = P(1148 + i * 14, y)
        d.box((p.x, p.y - 0.26, 2.47), (0.24, 0.02, 0.2), c)
        d.box((p.x, p.y - 0.272, 2.47), (0.17, 0.01, 0.1), "White")
    # inside the bar: work top, shelves, bottles, glasses
    a = P(1240, 362)
    end = P(1260, 0).x          # from here on stands the DishStation (make_beer.py)
    lo = a.x - 2.85
    tap_x = P(1244.5, 0).x      # Beer Tap center: carve an open recessed keg bay directly underneath
    bay_lo, bay_hi = tap_x - 0.295, min(end - 0.04, tap_x + 0.295)
    s.box(((lo + 0.05 + bay_lo) / 2, a.y, 0.45), (bay_lo - (lo + 0.05), 0.55, 0.9), "Wood")
    s.box(((bay_hi + end) / 2, a.y, 0.45), (end - bay_hi, 0.55, 0.9), "Wood")
    s.box(((bay_lo + bay_hi) / 2, a.y + 0.255, 0.45), (bay_hi - bay_lo, 0.04, 0.9), "WoodDark")
    s.box(((bay_lo + bay_hi) / 2, a.y, 0.014), (bay_hi - bay_lo, 0.53, 0.028), "MetalDark")
    s.box(((bay_lo + bay_hi) / 2, a.y - 0.255, 0.885), (bay_hi - bay_lo, 0.03, 0.03), "WoodDark")
    s.box(((lo + end) / 2, a.y, 0.93), (end - lo, 0.6, 0.06), "Granite")
    for k, z in enumerate((1.45, 1.85)):
        # the lower shelf makes room for the coffee machine and the fan
        lo = a.x - (0.95 if k == 0 else 2.7)
        hi = end if k == 0 else a.x + 2.7
        d.box(((lo + hi) / 2, a.y + 0.12, z), (hi - lo, 0.28, 0.04), "WoodDark")
        for i in range(26):
            x = a.x - 2.55 + i * 0.2
            if k == 1 and i > 15:
                d.cyl((x, a.y + 0.1, z + 0.09), 0.045, 0.14, "Glass", 0.055, 7)
                continue
            c = random.choice(("BottleG", "BottleB", "Yellow", "Glass", "Red", "Orange", "White", "BottleG"))
            h = random.uniform(0.2, 0.27)
            if x < lo + 0.08 or x > hi - 0.06:
                continue
            d.cyl((x, a.y + 0.1, z + 0.02 + h / 2), 0.045, h, c, n=7)
            d.cyl((x, a.y + 0.1, z + 0.05 + h), 0.018, 0.08, c, n=6)
    p = P(1372, 440)
    d.box((p.x, p.y, 1.6), (0.3, 1.6, 0.04), "WoodDark")
    for i, c in enumerate(("Orange", "Yellow", "Yellow", "Orange")):
        d.box((p.x, p.y - 0.5 + i * 0.33, 1.75), (0.2, 0.27, 0.26), c)
    # posters of the dishes, on the wall that faces the terrace
    for i in range(5):
        q = P(851, 340 + i * 33)
        x = q.x - T / 2 - 0.02
        d.box((x, q.y, 1.85), (0.03, 0.62, 0.95), "Red" if i % 2 else "Yellow")
        d.box((x - 0.012, q.y, 1.78), (0.03, 0.52, 0.66), "PlasterIn")
        d.box((x - 0.02, q.y, 2.2), (0.03, 0.4, 0.09), "White")
        c = ("Bun", "Yellow", "Orange", "Bun", "Cushion")[i]
        d.cyl((x - 0.02, q.y, 1.78), 0.2, 0.05, "White", n=10, rot=(0, 90, 0))
        d.cyl((x - 0.035, q.y, 1.78), 0.14, 0.06, c, n=8, rot=(0, 90, 0))
        d.cyl((x - 0.045, q.y + 0.05, 1.74), 0.06, 0.07, "Leaf", n=6, rot=(0, 90, 0))
    for x, y in KITCHEN_LAMPS:
        p = P(x, y)
        d.box((p.x, p.y, 2.95), (1.5, 0.36, 0.08), "MetalDark")
        d.box((p.x, p.y, 2.9), (1.4, 0.26, 0.04), "White")
    # a tiled splash-back
    a, b = P(855, 0).x, P(1800, 0).x
    d.box(((a + b) / 2, P(0, 119).y - 0.165, 1.2), (b - a, 0.03, 0.5), "White")
    # here and there the plaster has come off
    for a, b, z, w, h in (((1075, 112.8), (1076, 112.8), .42, 1.1, .62), ((1512, 111.9), (1513, 111.9), 2.35, .9, .5), ((1760, 111.4), (1761, 111.4), .5, .8, .7),
                          ((1821.98, 250), (1822.02, 251), .45, 1.2, .7), ((1829.62, 440), (1829.66, 441), 2.2, .9, .55), ((1745, 575.5), (1744, 575.55), .4, 1.0, .6),
                          ((839.91, 215), (839.87, 214), .38, 1.0, .6), ((841.7, 262), (841.66, 261), 2.25, .8, .5)):
        bricks(d, P(*a), P(*b) - P(*a), z, w, h)
    export("Building", s, d)


def curtain(d, p, along, width, color):
    """Cloth gathered by a rope at waist height and fastened at the post."""
    along = along.normalized()
    out = Vector((-along.y, along.x))
    rows = ((2.72, 1.0, 0), (2.1, 0.85, 0), (1.6, 0.55, 0), (1.15, 0.24, 0), (0.7, 0.42, 0), (0.12, 0.5, 0))
    n = 9
    v = []
    for z, w, _ in rows:
        for i in range(n):
            q = p + along * (0.06 + width * w * i / (n - 1)) + out * (0.05 * (1 if i % 2 else -1) * (0.5 + w))
            v.append((q.x, q.y, z))
    m = len(v)
    v += [(x + out.x * 0.03, y + out.y * 0.03, z) for x, y, z in v]
    f = []
    for r in range(len(rows) - 1):
        for i in range(n - 1):
            a = r * n + i
            f += [(a, a + 1, a + n + 1, a + n), (m + a, m + a + n, m + a + n + 1, m + a + 1)]
    for i in range(n - 1):
        a = (len(rows) - 1) * n + i
        f += [(i, m + i, m + i + 1, i + 1), (a, a + 1, m + a + 1, m + a)]
    for r in range(len(rows) - 1):
        a, b = r * n, r * n + n - 1
        f += [(a, a + n, m + a + n, m + a), (b, m + b, m + b + n, b + n)]
    d.add(v, f, color)
    q = p + along * (0.06 + width * 0.12)
    d.cyl((q.x, q.y, 1.15), 0.14, 0.07, "White", n=8)


def terrace():
    s, d = Shape(), Shape()
    post = lambda p, z0=0.0: s.box((p.x, p.y, (z0 + 2.9) / 2), (0.17, 0.17, 2.9 - z0), "Yellow")
    north = PS([(483, 345), (477, 478), (470, 612)])
    south = PS([(465, 790), (459, 910), (454, 1030), (448, 1150)])
    back = PS([(490, 316), (610, 312), (730, 308), (838, 305)])
    end = PS([(448, 1150), (580, 1150), (715, 1150), (850, 1150)])
    fence = PS([(854, 640), (854, 800), (854, 970)])
    for line in (north, south, end):
        for a, b in zip(line, line[1:]):
            stone_wall(s, d, a, b, 0.3, 0, 0.85, a is line[0])
            s.wall(a, b, 0.38, 0.85, 0.91, "Granite", False)
    for p in north + south + back[:-1] + end[1:] + fence + PS([(1100, 634), (1350, 634), (1606, 634)]):
        post(p)
    for a, b in ((north[0], south[-1]), (end[0], end[-1]), (back[0], back[-1]), (fence[0], end[-1]), (P(854, 634), P(1606, 634))):
        s.wall(a, b, 0.2, 2.72, 2.98, "Yellow")
    # lattice toward the gravel parking
    for a, b in zip(back, back[1:]):
        s.wall(a, b, 0.14, 0, 0.6, "WoodDark", False)
        u, length = (b - a).normalized(), (b - a).length
        turn = math.degrees(math.atan2(u.y, u.x))
        m = (a + b) / 2
        tall, z0 = 2.12, 0.6
        for k in range(int(-tall / 0.34), int(length / 0.34) + 1):     # diagonals, cut off at the frame
            for flip in (False, True):
                lo, hi = max(0, k * 0.34), min(length, k * 0.34 + tall)
                if hi - lo < 0.06:
                    continue
                x, z = (lo + hi) / 2, z0 + (lo + hi) / 2 - k * 0.34
                q = a + u * (length - x if flip else x)
                d.box((q.x, q.y, z), ((hi - lo) * 1.414, 0.014, 0.035), "White", (0, 45 if flip else -45, turn))
        s.box((m.x, m.y, 1.65), (length, 0.02, 0.05), "White", (0, 0, turn))
        s.box((m.x, m.y, 2.1), (length, 0.02, 0.05), "White", (0, 0, turn))
    # blue curtains on the street side
    for line in (north, south):
        for i, p in enumerate(line):
            u = (line[-1] - line[0]).normalized()
            if i < len(line) - 1:
                curtain(d, p, u, 1.25, "Blue")
            if i > 0:
                curtain(d, p, -u, 1.25, "BlueDark")
    # rope round the post at the entrance
    for k in range(5):
        d.cyl((north[-1].x, north[-1].y, 1.5 + k * 0.05), 0.135, 0.045, "PlasterIn", n=8, rot=(random.uniform(-8, 8), random.uniform(-8, 8), 0))
    # the little fence between the terrace and the garden
    a, b = P(854, 800), P(854, 1150)
    for z in (0.3, 0.66):
        s.wall(a, b, 0.04, z, z + 0.08, "Wood", False)
    for k in range(int((b - a).length / 0.2)):
        q = a + (b - a).normalized() * (0.15 + k * 0.2)
        d.box((q.x - 0.035, q.y, 0.45), (0.025, 0.11, 0.8), "Wood")
        d.box((q.x - 0.035, q.y, 0.87), (0.024, 0.078, 0.078), "Wood", (45, 0, 0))
    # garden: stone wall on the right, hedge along the bottom
    stone_wall(s, d, P(1612, 582), P(1637, 1160), 0.35, 0, 2.0)
    s.wall(P(1612, 582), P(1637, 1160), 0.45, 2.0, 2.07, "Granite", False)
    q = P(1247, 1160)
    s.box((q.x, q.y, 0.55), (17.1, 0.4, 1.1), "Hedge")        # only for bumping into, hidden by the leaves
    d.T = Matrix.Translation((q.x, q.y, 0))
    foliage(d, row_of_balls(17.4, 0.85, 1.4), 0.1, 0.35, 3600, 0.12)
    d.T = Matrix()    # strings of bulbs over the garden
    for x0, y0, x1, y1 in ((854, 660, 1625.75, 900), (1606, 640, 854, 900), (854, 970, 1630.5, 1010)):
        p, q = P(x0, y0), P(x1, y1)
        prev = None
        for k in range(25):
            t = k / 24
            r = p.lerp(q, t).to_3d() + Vector((0, 0, 3.05 - math.sin(t * math.pi) * 0.12))
            if prev:
                m, u = (r + prev) / 2, r - prev
                d.box(m, (u.length, 0.015, 0.015), "Black", (0, -math.degrees(math.asin(u.z / u.length)), math.degrees(math.atan2(u.y, u.x))))
            if k % 2:
                d.ball(r - Vector((0, 0, 0.07)), 0.05, random.choice(("Yellow", "White", "Red", "Yellow")))
            prev = r
    for x, y in ((1625.75, 900), (1630.5, 1010)):       # they stand on the wall, not in it
        q = P(x, y)
        s.box((q.x, q.y, 2.585), (0.1, 0.1, 1.03), "WoodDark")
        s.box((q.x, q.y, 2.085), (0.2, 0.2, 0.03), "MetalDark")
    export("Terrace", s, d)


def hip(s, x0, x1, y0, y1, z, h, rows):
    """Tiled hip roof over a plan rectangle."""
    a, b = P(x0, y1), P(x1, y0)
    half = min(b.x - a.x, b.y - a.y) / 2
    for k in range(rows):
        i0, i1 = half * k / rows, min(half * (k + 1) / rows, half - 0.02)
        z0, z1 = z + h * k / rows, z + h * (k + 1) / rows
        low = [(a.x + i0 - 0.05, a.y + i0 - 0.05), (b.x - i0 + 0.05, a.y + i0 - 0.05), (b.x - i0 + 0.05, b.y - i0 + 0.05), (a.x + i0 - 0.05, b.y - i0 + 0.05)]
        top = [(a.x + i1, a.y + i1), (b.x - i1, a.y + i1), (b.x - i1, b.y - i1), (a.x + i1, b.y - i1)]
        v = [(*p, z0 - 0.07) for p in low] + [(*p, z0) for p in low] + [(*p, z1) for p in top]
        s.add(v, [(3, 2, 1, 0), (8, 9, 10, 11)] + [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)] + [(4 + i, 4 + (i + 1) % 4, 8 + (i + 1) % 4, 8 + i) for i in range(4)],
              "Tile1" if k % 2 else "Tile2")


def roof():
    s, d = Shape(), Shape()
    for x0, x1, y0, y1, c in ((440, 850, 285, 1165, "Pine"), (850, 1606, 343, 645, "Pine"), (843, 1830, 112, 343, "PlasterIn"), (1606, 1830, 343, 578, "PlasterIn")):
        a, b = P(x0, y1), P(x1, y0)
        s.box(((a.x + b.x) / 2, (a.y + b.y) / 2, 3.04), (b.x - a.x, b.y - a.y, 0.08), c)
    for x0, x1, y0, y1, step in ((440, 848, 285, 1165, 11), (852, 1600, 345, 645, 11)):     # board joints
        x = x0 + step
        while x < x1:
            a, b = P(x, y1), P(x, y0)
            d.box((a.x, (a.y + b.y) / 2, 2.998), (0.018, b.y - a.y, 0.012), "PineDark")
            x += step
    for y in range(400, 1150, 125):
        s.wall(P(486 - (y - 345) * 0.0435, y), P(850, y), 0.16, 2.8, 3.0, "PineDark", False)
    for x in range(960, 1600, 130):
        if not 1070 < x < 1405:
            s.wall(P(x, 352), P(x, 632), 0.16, 2.8, 3.0, "PineDark", False)
        else:
            s.wall(P(x, 516), P(x, 632), 0.16, 2.8, 3.0, "PineDark", False)
    hip(s, 812, 1862, 84, 655, 3.15, 2.5, 13)
    hip(s, 428, 884, 272, 1180, 3.15, 1.7, 10)
    for x0, x1, y0, y1 in ((428, 884, 272, 1180),):      # gutter
        a, b = P(x0, y1), P(x1, y0)
        d.box((a.x - 0.06, (a.y + b.y) / 2, 3.06), (0.13, b.y - a.y, 0.14), "DarkRed")
    # bulbs where the lights are
    for x, y in LAMPS:
        p = P(x, y)
        d.cyl((p.x, p.y, 2.86), 0.015, 0.28, "Black", n=5)
        d.cyl((p.x, p.y, 2.7), 0.17, 0.12, "Teal", 0.05, 9)
        d.ball((p.x, p.y, 2.63), 0.07, "White")
    # the name above the entrance, facing the street
    p = P(424, 701)
    d.T = Matrix.Translation((p.x - 0.02, p.y, 3.3)) @ Matrix.Rotation(math.radians(-90), 4, "Z")
    d.box((0, 0, 0), (2.9, 0.08, 0.85), "Yellow")
    d.T = d.T @ Matrix.Translation((0.12, -0.08, 0))
    d.text("ZORA", 0.95, "White", 0.1)
    d.T = Matrix()
    export("Roof", s, d)


LAMPS = [(660, 505), (660, 700), (660, 922), (960, 470), (1240, 580), (1500, 450)]
KITCHEN_LAMPS = [(1000, 230), (1330, 230), (1690, 300)]


# ================================================================ things to put in it
def dining_table(s, d):
    for x in (-0.36, 0.36):
        for y in (-0.52, 0.52):
            s.box((x, y, 0.36), (0.06, 0.06, 0.72), "Wood")
    # the cloth is one skin: no two faces lie in the same place, so nothing flickers
    nx, ny, X, Y, top, seam, hem, t = 10, 14, 0.464, 0.639, 0.752, 0.715, 0.57, 0.012
    xs, ys = [-X + 2 * X * i / nx for i in range(nx + 1)], [-Y + 2 * Y * j / ny for j in range(ny + 1)]
    c = lambda k: "Red" if k % 2 else "White"
    v = [(x, y, top) for y in ys for x in xs]
    f = [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i) for j in range(ny) for i in range(nx)]
    k = [c(i + j) for j in range(ny) for i in range(nx)]
    rim = [(i, 0) for i in range(nx)] + [(nx, j) for j in range(ny)] + [(i, ny) for i in range(nx, 0, -1)] + [(0, j) for j in range(ny, 0, -1)]
    low = len(v)
    v += [(xs[i], ys[j], seam) for i, j in rim]
    for n, (i, j) in enumerate(rim):
        n2 = (n + 1) % len(rim)
        a, b = rim[n2]
        f.append((j * (nx + 1) + i, low + n, low + n2, b * (nx + 1) + a))
        k.append(c(min(i, a) if j == b else min(j, b)))
    f.append(tuple(reversed(range(low, len(v)))))
    k.append("White")
    s.add(v, f, k)
    for side in (-1, 1):        # what hangs down
        for along, cells, reach in ((ys, ny, X), (xs, nx, Y)):
            ends = along if along is ys else [-X + t] + along[1:-1] + [X - t]
            v, f, k = [], [], []
            for p in ends:
                for r, z in ((reach, seam), (reach, hem), (reach - t, hem), (reach - t, seam)):
                    v.append((side * r, p, z) if along is ys else (p, side * r, z))
            for n in range(cells):
                for q in range(4):
                    f.append((4 * n + q, 4 * n + (q + 1) % 4, 4 * n + 4 + (q + 1) % 4, 4 * n + 4 + q))
                    k.append(c(n))
            f += [(3, 2, 1, 0), tuple(4 * cells + q for q in range(4))]
            k += [c(0 if side < 0 else nx - 1)] * 2 if along is ys else [c(0), c(cells - 1)]
            s.add(v, f, k)
    s.cyl((-0.06, 0.54, 0.84), 0.03, 0.17, "Red", 0.022, 7)
    s.cyl((0.02, 0.54, 0.84), 0.03, 0.17, "Yellow", 0.022, 7)
    s.box((0.13, 0.54, 0.8), (0.1, 0.06, 0.1), "MetalDark")
    d.box((0.13, 0.54, 0.86), (0.085, 0.035, 0.06), "White")


def chair(s, d):
    s.box((0, 0, 0.36), (0.42, 0.4, 0.05), "Wood")
    d.box((0, 0.01, 0.4), (0.38, 0.35, 0.045), "Cushion")
    for x in (-0.19, 0.19):
        s.box((x, 0, 0.185), (0.035, 0.05, 0.47), "Wood", (45, 0, 0))
        s.box((x * 0.9, 0, 0.185), (0.035, 0.05, 0.47), "Wood", (-45, 0, 0))
        s.box((x, -0.24, 0.6), (0.035, 0.05, 0.48), "Wood", (12, 0, 0))
    for z, y in ((0.6, -0.24), (0.78, -0.275)):
        s.box((0, y, z), (0.4, 0.025, 0.09), "Wood", (12, 0, 0))


def fridge(s, d):
    s.box((0, 0, 1.0), (0.85, 0.7, 2.0), "Orange")
    d.box((0, 0.352, 0.98), (0.7, 0.02, 1.35), "Black")
    d.box((0, 0.36, 1.84), (0.8, 0.03, 0.24), "Red")
    d.ball((0, 0.365, 1.84), 0.1, "Leaf", (1.6, 0.2, 0.8))
    for k in range(5):
        z = 0.36 + k * 0.26
        d.box((0, 0.368, z), (0.68, 0.02, 0.015), "White")
        for i in range(7):
            c = ("BottleB", "BottleG", "Orange", "Blue", "BottleG")[(k + i // 4) % 5]
            d.cyl((-0.28 + i * 0.093, 0.365, z + 0.09), 0.032, 0.15, c, n=6)
            d.cyl((-0.28 + i * 0.093, 0.365, z + 0.185), 0.013, 0.05, c, n=5)
    d.box((0.37, 0.39, 1.0), (0.03, 0.04, 0.5), "White")
    for i in range(6):
        d.box((-0.25 + i * 0.1, 0.355, 0.14), (0.05, 0.02, 0.12), "Black")


def cola_fridge(s, d):
    s.box((0, 0, 1.0), (0.75, 0.7, 2.0), "Red")
    d.box((0, 0.355, 1.0), (0.62, 0.02, 1.7), "DarkRed")
    d.cyl((-0.16, 0.36, 0.75), 0.085, 0.7, "BottleB", 0.06, 8)
    d.cyl((-0.16, 0.36, 1.25), 0.06, 0.3, "BottleB", 0.028, 8)
    d.T = Matrix.Translation((0.1, 0.375, 1.05)) @ Matrix.Rotation(math.radians(90), 4, "Y") @ Matrix.Rotation(math.pi, 4, "Z")
    d.text("COLA", 0.42, "White", 0.02)
    d.T = Matrix()
    d.box((0, 0.36, 1.91), (0.7, 0.02, 0.14), "White")


def menu_board(s, d):      # old FAST FOOD board, no longer exported; see menuboard_backup
    s.box((0, 0, 1.05), (1.7, 0.1, 1.7), "Red")
    s.box((-0.7, 0, 0.1), (0.08, 0.5, 0.2), "Red")
    s.box((0.7, 0, 0.1), (0.08, 0.5, 0.2), "Red")
    d.box((0, 0.055, 1.05), (1.56, 0.02, 1.6), "White")
    for z in (1.76, 0.36):
        for i in range(7):
            d.box((-0.66 + i * 0.22, 0.068, z), (0.19, 0.01, 0.15), "Wood")
            d.cyl((-0.66 + i * 0.22, 0.075, z), 0.055, 0.015, ("Bun", "Yellow", "Red", "Leaf")[i % 4], n=7, rot=(90, 0, 0))
    d.T = Matrix.Translation((0, 0.072, 1.55)) @ Matrix.Rotation(math.pi, 4, "Z")
    d.text("FAST FOOD", 0.2, "Black", 0.01)
    d.T = Matrix()
    for c in range(3):
        for r in range(9):
            w = random.uniform(0.2, 0.34)
            d.box((0.7 - c * 0.5 - w / 2, 0.068, 1.36 - r * 0.1), (w, 0.01, 0.028), "Black")
            d.box((0.7 - c * 0.5 - 0.41, 0.068, 1.36 - r * 0.1), (0.05, 0.01, 0.028), "Red")


def happy_hour(s, d):
    for lean, y in ((12, 0.13), (-12, -0.13)):
        s.box((0, y, 0.52), (0.6, 0.03, 1.05), "Metal", (lean, 0, 0))
    d.T = Matrix.Translation((0, 0.15, 0.52)) @ Matrix.Rotation(math.radians(12), 4, "X")
    d.box((0, 0, 0), (0.52, 0.02, 0.95), "Blue")
    d.cyl((-0.1, 0.012, -0.03), 0.075, 0.02, "Teal", 0.03, 8, (90, 0, 0))
    d.box((-0.1, 0.012, 0.02), (0.15, 0.02, 0.2), "Teal")
    d.box((0.09, 0.012, 0.02), (0.15, 0.02, 0.2), "Orange")
    for i in range(6):
        d.box((-0.1 + i * 0.04, 0.02, -0.22), (0.022, 0.02, 0.16), "Yellow", (0, random.uniform(-30, 30), 0))
    d.box((0, 0.012, -0.39), (0.48, 0.02, 0.1), "Red")
    d.T = d.T @ Matrix.Translation((0, 0.02, 0.36)) @ Matrix.Rotation(math.pi, 4, "Z")
    d.text("HAPPY", 0.15, "Yellow", 0.01)
    d.T = d.T @ Matrix.Translation((0, 0, -0.14))
    d.text("HOUR 17-19", 0.085, "White", 0.01)
    d.T = Matrix()


def gumball(s, d):
    """A real box behind the window; Unity adds the pane (RestaurantBuilder). A few balls lie on the bottom."""
    s.box((0, 0, 0.45), (0.62, 0.42, 0.84), "Yellow")
    s.box((0, -0.17, 1.2), (0.62, 0.08, 0.66), "Yellow")
    for x in (-0.28, 0.28):
        s.box((x, 0.04, 1.2), (0.06, 0.34, 0.66), "Yellow")
    s.box((0, 0.04, 1.48), (0.5, 0.34, 0.1), "Yellow")
    s.box((0, 0, 0.03), (0.7, 0.5, 0.06), "Red")
    d.box((0, 0, 1.555), (0.64, 0.44, 0.05), "Blue")
    d.box((0, -0.1265, 1.15), (0.5, 0.005, 0.56), "PlasterIn")
    for x in (-0.24, 0.24):      # frame
        d.box((x, 0.212, 1.15), (0.02, 0.012, 0.56), "Metal")
    for z in (0.88, 1.42):
        d.box((0, 0.212, z), (0.46, 0.012, 0.02), "Metal")
    # let them drop and roll until none overlaps another
    own, r = random.Random(5), 0.052
    balls = [Vector((own.uniform(-.18, .18), own.uniform(-.06, .14), 0.95 + k * 0.09)) for k in range(17)]
    for step in range(1500):
        for b in balls:
            b.z -= 0.002
        for _ in range(6):
            for i, a in enumerate(balls):
                for b in balls[:i]:
                    gap = a - b
                    if gap.length < 2 * r:
                        push = gap.normalized() * ((2 * r - gap.length) / 2)
                        a += push
                        b -= push
                a.x, a.y, a.z = max(-.25 + r, min(.25 - r, a.x)), max(-.12 + r, min(.2 - r, a.y)), max(0.872 + r, a.z)
    print("BALLS closest", round(min((a - b).length for i, a in enumerate(balls) for b in balls[:i]) / (2 * r), 3), "highest", round(max(b.z for b in balls), 2))
    for i, b in enumerate(balls):
        d.ball(b, r, ("Red", "Yellow", "Blue", "Pink", "Leaf", "Orange")[i % 6], sub=2)
    for x in (-0.14, 0.14):
        d.box((x, 0.215, 0.68), (0.18, 0.02, 0.2), "Black")
        d.cyl((x, 0.235, 0.7), 0.05, 0.03, "Metal", n=8, rot=(90, 0, 0))
        d.box((x, 0.215, 0.4), (0.14, 0.02, 0.12), "Black")


def keg(s, d):
    s.cyl((0, 0, 0.3), 0.2, 0.56, "Metal", n=12)
    for z in (0.04, 0.2, 0.4, 0.57):
        d.cyl((0, 0, z), 0.215, 0.04, "Metal", n=12)
    d.cyl((0, 0, 0.3), 0.207, 0.11, "Blue", n=12)
    d.cyl((0, 0, 0.595), 0.17, 0.01, "MetalDark", n=12)


def coffee_machine(s, d):
    s.box((0, 0, 0.24), (0.95, 0.5, 0.48), "Metal")
    d.box((0, 0.26, 0.16), (0.85, 0.04, 0.22), "Black")
    s.box((0, 0.3, 0.04), (0.85, 0.12, 0.04), "MetalDark")
    for x in (-0.22, 0.22):
        d.cyl((x, 0.31, 0.26), 0.05, 0.06, "MetalDark")
        d.box((x, 0.4, 0.25), (0.04, 0.16, 0.03), "Black")
    for i in range(5):
        d.cyl((-0.34 + i * 0.16, 0.02, 0.53), 0.045, 0.09, "White", 0.055, 8)
    d.box((0.3, -0.02, 0.53), (0.35, 0.4, 0.1), "BlueDark", (0, 6, 8))


def fan(s, d):
    s.cyl((0, 0, 0.02), 0.13, 0.04, "White", n=10)
    s.cyl((0, 0, 0.2), 0.02, 0.36, "White")
    s.cyl((0, 0.02, 0.48), 0.2, 0.09, "White", n=12, rot=(90, 0, 0))
    d.cyl((0, 0.07, 0.48), 0.17, 0.02, "Glass", n=12, rot=(90, 0, 0))
    for a in (0, 60, 120):
        d.box((0, 0.085, 0.48), (0.34, 0.012, 0.035), "White", (0, a, 0))


def steel_fridge(s, d):
    s.box((0, 0, 1.05), (1.3, 0.8, 2.1), "Metal")
    for x in (-0.32, 0.32):
        d.box((x, 0.41, 1.12), (0.6, 0.03, 1.8), "White")
        d.box((x * 0.2, 0.45, 1.15), (0.03, 0.05, 0.5), "MetalDark")


def sink(s, d):
    s.box((0, 0, 0.44), (1.6, 0.7, 0.88), "Metal")
    for x in (-0.38, 0.38):
        d.box((x, 0.02, 0.885), (0.62, 0.48, 0.02), "MetalDark")
        d.cyl((x, -0.24, 1.0), 0.02, 0.24, "White")
        d.box((x, -0.14, 1.12), (0.03, 0.22, 0.03), "White")
    for i in range(5):
        d.cyl((-0.66 + i * 0.05, 0.1, 0.98), 0.12, 0.015, "White", n=10, rot=(0, 80, 0))


def work_table(s, d):
    s.box((0, 0, 0.86), (2.2, 0.9, 0.06), "Metal")
    s.box((0, 0, 0.25), (2.05, 0.75, 0.04), "Metal")
    for x in (-1.02, 1.02):
        for y in (-0.38, 0.38):
            s.box((x, y, 0.42), (0.06, 0.06, 0.84), "MetalDark")
    d.box((-0.6, 0.05, 0.905), (0.5, 0.32, 0.03), "Wood")
    for i in range(4):
        d.cyl((-0.75 + i * 0.1, 0.05, 0.94), 0.06, 0.03, "Red", n=8)
    d.ball((0.1, 0, 0.98), 0.1, "Leaf", (1, 1, .8), rough=.08)
    d.cyl((0.6, 0.1, 0.96), 0.15, 0.14, "Metal", 0.19, 10)
    for x in (-0.6, 0.1, 0.7):
        d.cyl((x, 0, 0.36), 0.16, 0.18, random.choice(("Metal", "MetalDark")), n=10)


def rack(s, d):
    for x in (-0.78, 0.78):
        for y in (-0.2, 0.2):
            s.box((x, y, 1.0), (0.04, 0.04, 2.0), "MetalDark")
    for z in (0.2, 0.75, 1.3, 1.85):
        s.box((0, 0, z), (1.6, 0.46, 0.04), "Metal")
        x = -0.65
        while x < 0.6 and z < 1.8:
            w = random.uniform(0.22, 0.4)
            c = random.choice(("Wood", "Wood", "White", "Yellow", "Red", "Leaf"))
            s.box((x + w / 2, 0, z + 0.15), (w, 0.36, random.uniform(0.2, 0.28)), c)
            x += w + 0.05


def hood(s, d):
    """Hangs above the grill and the fryers. Origin on the floor."""
    s.prism([(-1.9, -0.45), (1.9, -0.45), (1.9, 0.45), (-1.9, 0.45)], 2.2, 2.36, "Metal")
    s.prism([(-1.4, -0.45), (1.4, -0.45), (1.4, 0.1), (-1.4, 0.1)], 2.36, 2.7, "Metal")
    s.box((0, -0.25, 2.85), (0.5, 0.4, 0.3), "MetalDark")
    d.box((0, 0, 2.19), (3.6, 0.7, 0.02), "MetalDark")


def hedge(s, d):
    s.box((0, 0, 0.42), (1.75, 0.38, 0.84), "Hedge")
    foliage(d, row_of_balls(2.1, 0.78, 1.08), 0.09, 0.35, 560)


def bush(flower=None, tall=1.0):
    def make(s, d):
        s.cyl((0, 0, 0.3 * tall), 0.3, 0.6 * tall, "Hedge", n=7)
        balls = [(0, 0, 0.42 * tall, 0.44)]
        for k in range(7):
            a = k * 0.9 + random.uniform(-.2, .2)
            balls.append((math.cos(a) * .36, math.sin(a) * .36, random.uniform(.28, .5) * tall, random.uniform(.25, .34)))
        for k in range(4):
            a = k * 1.6
            balls.append((math.cos(a) * .2, math.sin(a) * .2, random.uniform(.68, .85) * tall, random.uniform(.24, .3)))
        foliage(d, balls, 0.085, 0.35, 400)
        leaves = list(d.v)
        for _ in range(26 if flower else 0):
            a, z = random.uniform(0, 6.28), random.uniform(.35, 1.0)
            r = .66 * math.sqrt(max(.05, 1 - (z - .45) ** 2 * 2.2))
            spot = Vector((math.cos(a) * r, math.sin(a) * r, z * tall))      # on the nearest leaf, not in the air
            d.ball(min(leaves, key=lambda q: (q - spot).length_squared), random.uniform(.045, .07), flower)
    return make


def tree(s, d):
    s.cyl((0, 0, 1.2), 0.17, 2.4, "WoodDark", 0.11, 7)
    s.cyl((0.35, 0.1, 2.5), 0.08, 1.1, "WoodDark", 0.05, 6, (0, 40, 0))
    s.cyl((-0.3, 0.05, 2.5), 0.07, 1.0, "WoodDark", 0.04, 6, (0, -38, 0))
    balls = [(0, 0, 3.4, 1.0), (0.8, 0.2, 3.15, 0.72), (-0.75, 0.3, 3.1, 0.75), (0.1, -0.75, 3.1, 0.72), (0.1, 0.45, 4.1, 0.72)]
    for k in range(16):
        a, z = k * 2.4, random.uniform(2.75, 4.4)
        r = 1.25 * math.sqrt(max(.05, 1 - ((z - 3.4) / 1.25) ** 2))
        balls.append((math.cos(a) * r, math.sin(a) * r, z, random.uniform(.3, .45)))
    foliage(d, balls, 0.17, 0.4, 760, 0.22)


def cypress(s, d):
    s.cyl((0, 0, 1.0), 0.16, 2.0, "WoodDark", 0.12, 6)
    balls = []
    for k in range(30):
        t = k / 29
        r = .5 * math.sin(math.pi * (.2 + .78 * t) ** .75) + .07
        balls.append((random.uniform(-.06, .06), random.uniform(-.06, .06), .55 + t * 4.3, r * random.uniform(.9, 1.1)))
    foliage(d, balls, 0.13, 0.35, 420, 0.2)

def car(color):
    def make(s, d):
        half = 0.82
        profile = [(-2.0, .35), (2.0, .35), (2.05, .75), (1.2, .92), (-2.0, .95)]
        s.add([(-half, y, z) for y, z in profile] + [(half, y, z) for y, z in profile], [(4, 3, 2, 1, 0), (5, 6, 7, 8, 9)] + [(i, (i + 1) % 5, 5 + (i + 1) % 5, 5 + i) for i in range(5)], color)
        cab = [(-1.75, .94), (1.05, .92), (.35, 1.45), (-1.45, 1.47)]
        s.add([(-half + .06, y, z) if z < 1 else (-half + .18, y, z) for y, z in cab] + [(half - .06, y, z) if z < 1 else (half - .18, y, z) for y, z in cab],
              [(3, 2, 1, 0), (4, 5, 6, 7)] + [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)], "Black")
        d.box((0, -.55, 1.475), (1.3, 1.75, .05), color)
        for x in (-.7, .7):
            d.box((x, -.45, 1.2), (.07, .1, .5), color, (0, 13 if x > 0 else -13, 0))
            d.box((x * .86, 2.03, .68), (.3, .06, .14), "White")
            d.box((x * .9, -2.01, .78), (.22, .05, .16), "Red")
        for x in (-half, half):
            for y in (-1.25, 1.25):
                s.cyl((x * .96, y, .33), .33, .22, "Black", n=12, rot=(0, 90, 0))
                d.cyl((x * 1.04, y, .33), .18, .12, "Metal", n=8, rot=(0, 90, 0))
        d.box((0, 2.04, .45), (1.5, .08, .16), "MetalDark")
        d.box((0, -2.02, .45), (1.5, .08, .16), "MetalDark")
        d.box((0, 2.085, .47), (.45, .02, .11), "White")
    return make


def lamp_post(s, d):
    s.cyl((0, 0, 2.2), 0.06, 4.4, "MetalDark", 0.045, 7)
    s.cyl((0, 0, 0.12), 0.12, 0.24, "MetalDark", n=8)
    d.box((0, 0.45, 4.35), (0.05, 0.95, 0.05), "MetalDark")
    d.box((0, 0.9, 4.31), (0.2, 0.45, 0.08), "MetalDark")
    d.box((0, 0.9, 4.265), (0.15, 0.36, 0.02), "White")


def garden_wall(s, d):
    stone_wall(s, d, Vector((-1.5, 0)), Vector((1.5, 0)), 0.3, 0, 0.8)
    s.box((0, 0, .83), (3.04, .38, .06), "Granite")


def planter(s, d):
    s.cyl((0, 0, 0.22), 0.2, 0.44, "Tile1", 0.28, 9)
    foliage(d, [(math.cos(k * 1.3) * .12, math.sin(k * 1.3) * .12, random.uniform(.5, .72), random.uniform(.14, .19)) for k in range(8)], 0.05, 0.4, 110, 0.08)
    for k in range(12):
        a = k * 0.55
        d.ball((math.cos(a) * .25, math.sin(a) * .25, random.uniform(.55, .85)), .04, random.choice(("Pink", "Red", "White")))

land()
building()
terrace()
roof()
for name, make in {
    "DiningTable": dining_table, "Chair": chair, "BottleFridge": fridge, "ColaFridge": cola_fridge,  # MenuBoard: hand-made in Blender (Salty Service board), not built here any more
    "HappyHour": happy_hour, "Gumball": gumball, "Keg": keg, "CoffeeMachine": coffee_machine, "Fan": fan, "SteelFridge": steel_fridge,
    "Sink": sink, "WorkTable": work_table, "Rack": rack, "Hood": hood, "Hedge": hedge, "Tree": tree, "CarBlue": car("Car"),
    "CarRed": car("Red"), "CarWhite": car("White"), "LampPost": lamp_post, "Planter": planter,
    # the houses are made by make_houses.py
    "Bush": bush(), "Oleander": bush("Pink", 1.45), "Cypress": cypress, "GardenWall": garden_wall,
}.items():
    a, b = Shape(), Shape()
    make(a, b)
    export(name, a, b)
print("DONE")
