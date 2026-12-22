"""Gets models ready for the worn surfaces: soft shading, worn-off edges and coordinates in metres.

Used by the other make_*.py scripts right before they export: dress(objects).
Every loose part (a board, a leg, a cup) is treated on its own: the grain of wood runs along the board, and each board gets another
piece of the picture. The name of a material gets its kind behind it ("Teal~paint"); Unity (Editor/WornSurfaces.cs) reads that and
puts the picture of that kind on it.
"""
import math
import random

import bmesh
import bpy
from mathutils import Vector

KINDS = {
    "wood": "Wood WoodDark Pine PineDark Board BoardDark Desk DeskDark PencilWood",
    "paint": "Teal Red DarkRed Orange Yellow Blue BlueDark White Black Cherry CherryDark Cream Tub TubDark Till TillDark Plastic PlasticDark Bezel CrateRed CrateRedDark "
             "BagRed BagDark BagCream Car Grip Gold Shutter Plum Pot KetchupCap MayoCap Cover JuiceTop Rubber RubberLight Seat SeatDark Keys Band",
    "metal": "Metal MetalDark Steel SteelDark Chrome Wire Leg Brass BrassDark Copper VatDark Rim",
    "stone": "Granite Stone StoneDark Stone1 Stone2 Stone3 Mortar Tile1 Tile2 Brick1 Brick2 Brick3 Rock",
    "cloth": "Cushion Cloth ClothStripe Mat MatDark Top Top2 Bottom Belt Hat Vest VestDark Hair Shoes",
    "food": "Bun BunLight BunDark Patty Cooked Raw Cheese Lettuce LettuceDark Tomato TomatoLight Fry FryDark Bean BeanDark Grounds",
    "china": "China ChinaDark Ceramic Tile TileTeal Paper PaperEdge Mayo BottleG BottleB BottleBrown",
    "cork": "Cork CorkDark",
    "skin": "Skin SkinDark Fin FinDark",
}
KIND = {n: k for k, names in KINDS.items() for n in names.split()}
LEAVES = {"Leaf", "LeafDark", "Hedge", "Pink", "Grass", "Lawn", "Blade1", "Blade2", "Blade3", "Plant", "PlantDark"}
_made = {}


def worn(m, kind):
    key = (m.name, kind)
    if key not in _made:
        c = m.copy()
        c.name = f"{m.name}~{kind}"
        _made[key] = c
    return _made[key]


def islands(bm):
    seen, out = set(), []
    for f in bm.faces:
        if f in seen:
            continue
        seen.add(f)
        stack, part = [f], []
        while stack:
            g = stack.pop()
            part.append(g)
            for v in g.verts:
                for h in v.link_faces:
                    if h not in seen:
                        seen.add(h)
                        stack.append(h)
        out.append(part)
    return out


def soften(me, angle):
    """Round things look round, flat things stay flat: every point leans towards the largest face it belongs to."""
    o = bpy.data.objects.new("soft", me)
    bpy.context.collection.objects.link(o)
    m = o.modifiers.new("w", "WEIGHTED_NORMAL")
    m.mode, m.weight, m.keep_sharp = "FACE_AREA", 60, True
    bpy.context.view_layer.update()
    done = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    normals = [Vector(c.vector) for c in done.corner_normals]
    bpy.data.objects.remove(o)
    me.normals_split_custom_set(normals)


def dress(objs, skip=(), angle=58, edge=0.0, weighted=True, green=False):
    """green: painted green, not leaves. skip: colours that keep their own pictures and coordinates. edge: how far the edges of plain boxes are worn off."""
    rnd = random.Random(5)
    plain = set()
    bpy.context.view_layer.update()
    for o in objs:
        me = o.data
        world, turn = o.matrix_world.copy(), o.matrix_world.to_3x3().normalized()
        names = [(m.name.split(".")[0].split("_")[-1] if m else "") for m in me.materials]
        kinds = [None if n in skip else KIND.get(n) for n in names]
        if green:
            kinds = ["paint" if n in ("Leaf", "LeafDark") else k for n, k in zip(names, kinds)]
        leafy = [n in LEAVES and not k for n, k in zip(names, kinds)]
        plain |= {n for n, k in zip(names, kinds) if not k}
        bm = bmesh.new()
        bm.from_mesh(me)
        if edge:
            sharp = []
            for part in islands(bm):
                if len(part) == 6 and all(len(f.verts) == 4 for f in part) and any(kinds[f.material_index] in ("wood", "paint", "metal", "cloth") for f in part):
                    edges = {e for f in part for e in f.edges}
                    if len(edges) == 12 and min(e.calc_length() for e in edges) > .024:
                        sharp += edges
            if sharp:
                bmesh.ops.bevel(bm, geom=sharp, offset=edge, offset_type="OFFSET", segments=1, profile=.5, affect="EDGES", clamp_overlap=True)
        uv = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")
        bm.normal_update()
        for part in islands(bm):
            off = Vector((rnd.random() * 7, rnd.random() * 7))
            if not any(kinds[f.material_index] for f in part):
                continue
            pts = [world @ v.co for v in {v for f in part for v in f.verts}]
            mid, top = sum(pts, Vector()) / len(pts), max(p.z for p in pts)
            side = [f for f in part if abs((turn @ f.normal).z) < .8]
            turned = len({round(math.atan2(*(turn @ f.normal).xy) * 8) for f in side}) > 6
            radius = sum((p - mid).xy.length for p in pts) / len(pts)
            longest = max((e for f in part for e in f.edges), key=lambda e: e.calc_length())
            axis = (world @ longest.verts[0].co - world @ longest.verts[1].co).normalized()
            for f in part:
                kind = kinds[f.material_index]
                if not kind:
                    continue
                n = turn @ f.normal
                flat = abs(n.z) > .75
                if kind == "wood":
                    u = axis - n * axis.dot(n)
                    if u.length < .35:
                        u = n.orthogonal()
                    u.normalize()
                    v = n.cross(u)
                    for l in f.loops:
                        p = world @ l.vert.co
                        l[uv].uv = (p.dot(u) + off.x, p.dot(v) + off.y)
                    continue
                # height above the floor (or the table) is kept for paint: there is more dirt down there
                lift = 0 if kind == "paint" else off.y
                tall = 1.9 / top if kind == "paint" and top > 1.9 else 1       # the picture is 2 metres high and starts again with the dirt of the floor
                if flat:
                    for l in f.loops:
                        p = world @ l.vert.co
                        l[uv].uv = (p.x + off.x, p.y - mid.y + 1.1 + lift)
                elif turned:
                    c = world @ f.calc_center_median()
                    a0 = math.atan2(c.y - mid.y, c.x - mid.x)
                    for l in f.loops:
                        p = world @ l.vert.co
                        a = math.atan2(p.y - mid.y, p.x - mid.x)
                        a += round((a0 - a) / (2 * math.pi)) * 2 * math.pi
                        l[uv].uv = (a * radius + off.x, p.z * tall + lift)
                else:
                    u = Vector((-n.y, n.x, 0)).normalized()
                    for l in f.loops:
                        p = world @ l.vert.co
                        l[uv].uv = (p.dot(u) + off.x, p.z * tall + lift)
        limit = math.radians(angle)
        for f in bm.faces:
            f.smooth = not leafy[f.material_index] if leafy else True
        for e in bm.edges:
            e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(math.pi) < limit and all(f.smooth for f in e.link_faces)
        bm.to_mesh(me)
        bm.free()
        for i, k in enumerate(kinds):
            if k:
                me.materials[i] = worn(me.materials[i], k)
        if weighted and len(me.polygons):
            soften(me, limit)
    print("DRESSED", ", ".join(o.name for o in objs[:4]), "| left plain:", " ".join(sorted(plain)))
