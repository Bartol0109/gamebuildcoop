"""Low-poly fish people: one FBX per character plus front and back previews.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_characters.py -- <fbx_dir> <preview_dir>
Add a character by adding a line to CAST. Characters face -Y, units are metres.
Each FBX has a body with ArmL/ArmR/LegL/LegR children whose origins are the joints.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

OUT, PREVIEW = [os.path.abspath(p) for p in sys.argv[sys.argv.index("--") + 1:][:2]]
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREVIEW, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)

N = 28  # segments around the body
# (t, half width, half depth): t = 0 at the belt, 1 at the top of the head
PROFILE = [(-0.14, .225, .19), (0, .24, .20), (.15, .26, .23), (.33, .285, .265), (.45, .33, .315), (.52, .335, .32),
           (.62, .32, .305), (.74, .285, .275), (.86, .215, .215), (.95, .125, .13), (1, .04, .04)]


def _slopes(k):
    """Gentle ones: the curve never swings out beyond the points it runs through."""
    d = [(b[k] - a[k]) / (b[0] - a[0]) for a, b in zip(PROFILE, PROFILE[1:])]
    return [d[0]] + [0 if p * q <= 0 else 2 * p * q / (p + q) for p, q in zip(d, d[1:])] + [d[-1]]


SLOPES = {k: _slopes(k) for k in (1, 2)}


def outline(t, k):
    for i, (p, q) in enumerate(zip(PROFILE, PROFILE[1:])):
        if t <= q[0]:
            break
    h = q[0] - p[0]
    u = (t - p[0]) / h
    m0, m1 = SLOPES[k][i] * h, SLOPES[k][i + 1] * h
    return (2 * u ** 3 - 3 * u * u + 1) * p[k] + (u ** 3 - 2 * u * u + u) * m0 + (3 * u * u - 2 * u ** 3) * q[k] + (u ** 3 - u * u) * m1


def material(name, hexa):
    m = bpy.data.materials.get(name)
    if not m:
        rgb = [int(hexa[i:i + 2], 16) / 255 for i in (0, 2, 4)]
        lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb]
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        m.diffuse_color = (*lin, 1)
        sh = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        sh.inputs["Base Color"].default_value = (*lin, 1)
        sh.inputs["Roughness"].default_value = 0.85
    return m


def darker(hexa, f=0.62):
    return "".join(f"{int(int(hexa[i:i + 2], 16) * f):02X}" for i in (0, 2, 4))


class Fish:
    def __init__(self, name, skin, fin, top=None, topc="FFFFFF", top2="FFFFFF", bottom="pants", botc="5B3430",
                 belt=None, hair=None, hairc="3A2418", hat=None, hatc="E5484D", extras=(), w=1.0, belly=0.0,
                 h=1.0, leg=1.0, eye=1.0, lid=None, tilt=0, frown=1.0, dorsal="round", shoes=None, seed=1):
        self.__dict__.update(locals())
        self.rng = random.Random(seed)
        self.H = 0.80 * leg
        self.colors = dict(Skin=skin, SkinDark=darker(skin), Fin=fin, FinDark=darker(fin, .72), Top=topc, Top2=top2,
                           Bottom=botc, Belt=belt or "222222", Hair=hairc, Hat=hatc, Shoes=shoes or "333333",
                           EyeWhite="FFFFFF", Black="16161C", Gold="FFD23F", White="F7F3E8", Red="E5484D")
        self.parts = []

    # ---- geometry helpers
    def z(self, t):
        return self.H + t * 1.12 * self.h

    def radius(self, t):
        t = max(PROFILE[0][0], min(1, t))
        for (a, x0, y0), (b, x1, y1) in zip(PROFILE, PROFILE[1:]):
            if t <= b:
                bump = self.belly * math.exp(-((t - .14) / .2) ** 2)
                return (outline(t, 1) * self.w + bump, outline(t, 2) * self.w + bump)

    def at(self, deg, t, out=1.0):
        """Point on the body surface; 0 degrees is the front, positive is +X."""
        rx, ry = self.radius(t)
        a = math.radians(deg)
        return Vector((math.sin(a) * rx * out, -math.cos(a) * ry * out, self.z(t)))

    def mesh(self, verts, faces, role, roles=None):
        me = bpy.data.meshes.new("part")
        me.from_pydata([tuple(v) for v in verts], [], faces)
        names = [role] + sorted(set(roles or []) - {role})
        for r in names:
            me.materials.append(material(f"{self.name}_{r}", self.colors[r]))
        if roles:
            for f, r in zip(me.polygons, roles):
                f.material_index = names.index(r)
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new("part", me)
        bpy.context.collection.objects.link(o)
        self.parts.append(o)
        return o

    def rings(self, rings, role, row_roles=None, caps=True):
        n = len(rings[0])
        verts = [v for r in rings for v in r]
        faces, roles = [], []
        for i in range(len(rings) - 1):
            for j in range(n):
                k = (j + 1) % n
                faces.append((i * n + j, i * n + k, (i + 1) * n + k, (i + 1) * n + j))
                roles.append(row_roles[i] if row_roles else role)
        if caps:
            faces += [tuple(range(n)), tuple(range(len(verts) - n, len(verts)))]
            roles += [roles[0], roles[-1]]
        return self.mesh(verts, faces, role, roles)

    def shell(self, t0, t1, out, role, rows=4, row_roles=None):
        """A closed garment around the body between two heights."""
        if rows > 1:
            rows, row_roles = rows * 2, [r for r in row_roles for _ in (0, 1)] if row_roles else None
        ts = [t0 + (t1 - t0) * i / rows for i in range(rows + 1)]
        return self.rings([[self.at(360 * j / N, t, out) for j in range(N)] for t in ts], role, row_roles)

    def patch(self, t0, t1, a0, a1, out, role, rows=4, cols=8, thick=.06):
        """A curved plate covering only part of the body (hair, aprons)."""
        rows, cols = rows * 2, cols * 2
        v, f = [], []
        for layer in (out, out - thick):
            for i in range(rows + 1):
                for j in range(cols + 1):
                    v.append(self.at(a0 + (a1 - a0) * j / cols, t0 + (t1 - t0) * i / rows, layer))
        w, s = cols + 1, (rows + 1) * (cols + 1)
        for i in range(rows):
            for j in range(cols):
                q = (i * w + j, i * w + j + 1, (i + 1) * w + j + 1, (i + 1) * w + j)
                f += [q, tuple(x + s for x in reversed(q))]
        edge = [j for j in range(w)] + [i * w + cols for i in range(1, rows + 1)] + \
               [rows * w + j for j in range(cols - 1, -1, -1)] + [i * w for i in range(rows - 1, 0, -1)]
        f += [(a, b, b + s, a + s) for a, b in zip(edge, edge[1:] + edge[:1])]
        return self.mesh(v, f, role)

    def tube(self, pts, r, role, n=5):
        pts, n = [Vector(p) for p in pts], {4: 8, 5: 10, 6: 12}.get(n, n)
        if 3 <= len(pts) < 9:       # round the corners
            q = [pts[0] * 2 - pts[1]] + pts + [pts[-1] * 2 - pts[-2]]
            pts = [.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3) for a, b, c, d in zip(q, q[1:], q[2:], q[3:]) for t in (0, .34, .67)] + [pts[-1]]
        rings = []
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            q = d.to_track_quat("Z", "Y")
            rings.append([p + q @ Vector((math.cos(2 * math.pi * j / n) * r, math.sin(2 * math.pi * j / n) * r, 0))
                          for j in range(n)])
        return self.rings(rings, role)

    def plate(self, pts, thick, role, plane="YZ"):
        """Extrude a 2D outline; plane names which axes the outline uses."""
        conv = (lambda a, b, c: (c, a, b)) if plane == "YZ" else (lambda a, b, c: (a, b, c))
        n = len(pts)
        v = [conv(a, b, s * thick / 2) for s in (-1, 1) for a, b in pts]
        c = [sum(p[i] for p in pts) / n for i in (0, 1)]
        v += [conv(c[0], c[1], s * thick * .75) for s in (-1, 1)]
        f = []
        for i in range(n):
            k = (i + 1) % n
            f += [(i, k, n + k, n + i), (k, i, 2 * n), (n + i, n + k, 2 * n + 1)]
        return self.mesh(v, f, role)

    def ball(self, loc, r, role, scale=(1, 1, 1), sub=2, rot=(0, 0, 0)):
        size = r * max(scale)
        sub = max(sub, 3 if size > .045 else 2 if size > .015 else 1)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
        m = Matrix.Translation(loc) @ Matrix.Rotation(math.radians(rot[2]), 4, "Z") @ \
            Matrix.Rotation(math.radians(rot[1]), 4, "Y") @ Matrix.Rotation(math.radians(rot[0]), 4, "X")
        v = [m @ Vector((p.co.x * r * scale[0], p.co.y * r * scale[1], p.co.z * r * scale[2])) for p in bm.verts]
        f = [tuple(x.index for x in q.verts) for q in bm.faces]
        bm.free()
        return self.mesh(v, f, role)

    def cone(self, a, b, r0, r1, role, n=8, flat=1.0):
        a, b, n = Vector(a), Vector(b), n * 2 if n > 5 else n
        q = (b - a).to_track_quat("Z", "Y")
        ring = [(math.cos(2 * math.pi * j / n), math.sin(2 * math.pi * j / n) * flat) for j in range(n)]
        return self.rings([[p + q @ Vector((x * r, y * r, 0)) for x, y in ring] for p, r in ((a, r0), (b, max(r1, .002)))], role)

    def join(self, name, origin):
        bpy.ops.object.select_all(action="DESELECT")
        for p in self.parts:
            p.select_set(True)
        bpy.context.view_layer.objects.active = self.parts[0]
        if len(self.parts) > 1:
            bpy.ops.object.join()
        o = bpy.context.object
        o.data.transform(Matrix.Translation(-Vector(origin)))
        o.location = origin
        o.name = o.data.name = name
        self.parts = []
        return o

    # ---- anatomy
    def build(self):
        self.rings([[self.at(360 * j / N, t) for j in range(N)] for t, _, _ in PROFILE], "Skin")
        self.face()
        self.dorsal_fin()
        self.clothes()
        self.hairdo()
        self.headwear()
        for e in self.extras:
            getattr(self, "x_" + e)()
        root = self.join(self.name, (0, 0, 0))
        limbs = [self.arm(s) for s in (-1, 1)] + [self.leg_part(s) for s in (-1, 1)]
        for o in limbs:
            o.parent = root
        return [root] + limbs

    def eye_pos(self, s):
        r = .138 * self.eye
        return Vector((s * r * .97, -self.radius(.72)[1] * .88, self.z(.735))), r

    def face(self):
        for s in (-1, 1):
            c, r = self.eye_pos(s)
            self.ball(c, r, "EyeWhite")
            self.ball(c + Vector((-s * r * .12, -r * .86, -r * .12)), r * .36, "Black", (1, .5, 1.1))
            if self.lid is not None:
                o = self.ball(c, r * 1.07, "Skin")
                bm = bmesh.new()
                bm.from_mesh(o.data)
                a = math.radians(s * self.tilt)
                res = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:],
                                             plane_co=c + Vector((0, 0, r * self.lid)),
                                             plane_no=(math.sin(a), 0, math.cos(a)), clear_inner=True)
                bmesh.ops.contextual_create(bm, geom=[g for g in res["geom_cut"] if isinstance(g, bmesh.types.BMEdge)])
                bm.to_mesh(o.data)
                bm.free()
            self.ball(self.at(s * 6, .605, 1.02), .014, "SkinDark", sub=1)
            # gill
            self.tube([self.at(s * a, t, 1.005) for a, t in ((88, .5), (98, .44), (92, .38))], .011, "SkinDark", 4)
        lip = [self.at(a, .515 - self.frown * .05 * (abs(a) / 68) ** 2.2, 1.05) for a in range(-68, 69, 17)]
        self.tube(lip, .034, "Skin", 6)
        self.tube([p + Vector((0, -.012, -.026)) for p in lip], .016, "SkinDark", 4)
        for a in (-36, -13, 13, 36):
            self.tube([self.at(a, .455, 1.0), self.at(a * .95, .42, 1.005), self.at(a * .8, .385, 1.0)], .009, "SkinDark", 4)

    def dorsal_fin(self):
        if not self.dorsal:
            return
        t0, t1, k = .12, .93 if not (self.hair or self.hat) else .66, 9
        inner, outer = [], []
        for i in range(k + 1):
            u = i / k
            t = t0 + (t1 - t0) * u
            y = self.radius(t)[1]
            bulge = math.sin(math.pi * min(1, u * .92 + .06))
            depth = {"round": .28 * bulge, "spiky": (.36 if i % 2 else .15) * bulge,
                     "low": .15 * bulge}[self.dorsal]
            inner.append((y * .9, self.z(t)))
            outer.append((y + depth, self.z(t)))
            if 0 < i < k:
                self.tube([(0, y * .98, self.z(t)), (0, y + depth * .9, self.z(t))], .016, "FinDark", 4)
        for i in range(k):
            self.plate([inner[i], outer[i], outer[i + 1], inner[i + 1]], .022, "Fin")

    def arm(self, s):
        x = self.radius(.3)[0] * (1.0 if not self.top else 1.05) + .02
        o = Vector((s * x, 0, self.z(.3)))
        L = .98 * self.h
        outline = [(-.045, .03), (-.085, -.18), (-.115, -.40), (-.085, -.57), (-.045, -.50), (0, -.62), (.045, -.50),
                   (.085, -.56), (.105, -.40), (.08, -.18), (.045, .03)]
        self.plate([(a, b * L) for a, b in outline], .055, "Fin")
        for yy in (-.045, 0, .045):
            self.tube([(s * .03, yy * .5, -.14 * L), (s * .036, yy, -.46 * L)], .009, "FinDark", 4)
        if self.top and self.top not in ("tank", "dress"):
            end = -.46 if self.top in ("hoodie", "chef", "suit") else -.2
            wide = end < -.3
            self.cone((0, 0, .05), (0, 0, end * L), .105 if wide else .075, .14 if wide else .115, "Top", 8, 1)
        for p in self.parts:
            p.data.transform(Matrix.Translation(o) @ Matrix.Rotation(math.radians(-s * 9), 4, "Y"))
        return self.join(f"{self.name}_Arm{'L' if s > 0 else 'R'}", o)

    def leg_part(self, s):
        hw = self.radius(0)[0]
        x, H = s * hw * .52, self.H
        o = Vector((x, 0, H - .1))
        if self.bottom == "pants":
            self.cone((x, 0, .07), (x, 0, H - .04), .088, hw * .5, "Bottom", 8)
        else:
            self.cone((x, 0, .05), (x, 0, H - .04), .05, .07, "Skin", 7)
            if self.bottom == "shorts":
                self.cone((x, 0, H * .5), (x, 0, H - .04), .13, hw * .5, "Bottom", 8)
        if self.shoes:
            self.ball((x, -.06, .05), .1, "Shoes", (.95, 1.7, .6), 1)
        else:
            self.cone((x, 0, .02), (x, 0, .12), .06, .045, "Fin", 7)
            toes = [(-.05, .07), (-.06, -.05), (-.105, -.19), (-.045, -.17), (0, -.235), (.045, -.17), (.105, -.19), (.06, -.05), (.05, .07)]
            foot = self.plate([(a + x + s * .015, b) for a, b in toes], .035, "Fin", "XY")
            foot.data.transform(Matrix.Translation((0, 0, .028)))
        return self.join(f"{self.name}_Leg{'L' if s > 0 else 'R'}", o)

    # ---- wardrobe
    def clothes(self):
        if self.bottom in ("pants", "shorts"):
            self.shell(-.14, .015, 1.06, "Bottom", 2)
        elif self.bottom == "skirt":
            flare = [(.02, 1.06), (-.12, 1.35), (-.3, 1.75)]
            self.rings([[Vector((self.at(360 * j / N, max(t, -.14), o + (.025 - .025 * math.cos(j * math.pi / 2) if t < 0 else 0))[:2] + (self.z(t),)))
                         for j in range(N)] for t, o in flare], "Bottom")
        if self.belt:
            self.shell(.0, .05, 1.09, "Belt", 1)
            p = self.at(0, .025, 1.12)
            self.box(p, (.13, .03, .06), "Gold")
        t = self.top
        if not t:
            return
        low = .045 if self.belt else -.03
        if t == "stripes":
            self.shell(low, .36, 1.065, "Top", 6, ["Top", "Top2"] * 3)
        else:
            self.shell(low, .31 if t in ("tank", "dress") else .36, 1.065, "Top", 4)
        if t == "hawaii":
            for i in range(13):
                a, u = i * 137.5 % 360, .06 + self.rng.random() * .24
                c = self.at(a, u, 1.075)
                self.ball(c, .042, "Top2", (1, .35, 1), 1, (0, 0, a))
                self.ball(self.at(a, u, 1.1), .016, "Gold", sub=1)
        if t in ("tank", "dress"):
            for s in (-1, 1):
                self.tube([self.at(s * 38, .29, 1.03), self.at(s * 48, .36, 1.0), self.at(s * 90, .385, 1.0),
                           self.at(s * 135, .36, 1.0), self.at(s * 145, .29, 1.03)], .022, "Top")
        if t in ("hawaii", "suit", "polo", "chef"):
            for s in (-1, 1):
                self.plate_on(s * 17, .335, (.15, .05, .07), "Top2" if t in ("polo", "chef") else "Top", s * 28)
            for u in (.08, .16, .24):
                self.ball(self.at(0, u, 1.08), .016, "Black" if t != "suit" else "Gold", sub=1)
        if t == "hoodie":
            self.patch(.3, .42, 95, 265, 1.2, "Top", 2, 6, .14)
            self.patch(.06, .17, -38, 38, 1.12, "Top2", 1, 4)
            for s in (-1, 1):
                self.tube([self.at(s * 10, .345, 1.08), self.at(s * 11, .24, 1.1)], .01, "White", 4)

    def box(self, c, size, role, rz=0, ry=0):
        v = [(x * size[0] / 2, y * size[1] / 2, z * size[2] / 2) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
        m = Matrix.Translation(c) @ Matrix.Rotation(math.radians(rz), 4, "Z") @ Matrix.Rotation(math.radians(ry), 4, "Y")
        return self.mesh([m @ Vector(p) for p in v], [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], role)

    def plate_on(self, a, t, size, role, ry=0):
        return self.box(self.at(a, t, 1.09), size, role, a, ry)

    # ---- hair and hats
    def hairdo(self):
        h = self.hair
        if not h:
            return
        if h in ("bob", "pony", "pigtails", "long", "slick"):
            # crown, then the back and sides so the face stays clear
            self.shell(.865, 1.0, 1.16, "Hair", 3)
            self.ball((0, 0, self.z(.985)), .085, "Hair", (1, 1, .55))
            low = {"bob": .5, "pony": .68, "pigtails": .68, "long": .2, "slick": .7}[h]
            self.patch(low, .89, 72, 288, 1.15, "Hair", 5, 10, .13)
        if h == "bob":
            self.patch(.83, .93, -68, 68, 1.16, "Hair", 2, 6, .12)
        if h == "pony":
            y = self.radius(.84)[1]
            for i, r in enumerate((.1, .12, .1, .065)):
                self.ball((0, y + .09 + i * .045, self.z(.86) - i * .13), r, "Hair", (1, 1, 1.15), 1)
            self.ball((0, y + .03, self.z(.87)), .06, "Red", sub=1)
        if h == "pigtails":
            for s in (-1, 1):
                p = self.at(s * 100, .78, 1.2)
                self.ball(p, .05, "Red", sub=1)
                for i, r in enumerate((.1, .085, .055)):
                    self.ball(p + Vector((s * (.08 + i * .03), 0, -.04 - i * .12)), r, "Hair", (1, 1, 1.2), 1)
        if h == "slick":
            for i in range(3):
                self.ball((0, -.08 + i * .09, self.z(.985) + .05 - i * .012), .115 - i * .012, "Hair", (1.1, 1.2, .75), 1)
        if h == "afro":
            for i in range(22):
                a, u = i * 137.5 % 360, (i + .5) / 22
                r = .27 * math.sqrt(u)
                self.ball((math.sin(math.radians(a)) * r, .06 - math.cos(math.radians(a)) * r * .9, self.z(.99) + .1 - u * .13), .115, "Hair", sub=1)
        if h == "mohawk":
            for i in range(7):
                a = -28 + i * 24
                d = Vector((0, math.sin(math.radians(a)), math.cos(math.radians(a))))
                b = Vector((0, .0, self.z(.86))) + d * .12
                self.cone(b, b + d * (.3 - abs(i - 2.5) * .02), .075, .01, "Hair", 5, .6)
        if h == "bald":
            for s in (-1, 1):
                for i in range(4):
                    self.ball(self.at(s * (85 + i * 24), .74, 1.08), .075, "Hair", (1, 1, .9), 1)
            for a in (-25, 0, 25):
                self.tube([(math.sin(math.radians(a)) * .05, .05, self.z(.97)), (a * .003, -.02, self.z(1) + .07), (a * .006, -.13, self.z(1) + .03)], .011, "Hair", 4)

    def headwear(self):
        z, r = self.z(.87), self.radius(.87)[0] * 1.12
        k = self.hat
        if k == "chef":
            self.cone((0, 0, z - .02), (0, 0, z + .2), r * 1.02, r * 1.08, "Hat", 12)
            for i in range(6):
                a = math.radians(i * 60)
                self.ball((math.cos(a) * r * .68, math.sin(a) * r * .68, z + .3), r * .68, "Hat", (1, 1, .85), 1)
            self.ball((0, 0, z + .37), r * .85, "Hat", (1, 1, .8))
        elif k == "cap":
            self.ball((0, 0, z), r * 1.06, "Hat", (1, 1, .95))
            self.ball((0, -r * 1.15, z + .015), r * .9, "Hat", (.95, 1, .09))
            self.ball((0, 0, z + r), .03, "Gold", sub=1)
        elif k == "straw":
            self.cone((0, 0, z), (0, 0, z + .035), r * 2.1, r * 1.95, "Hat", 14)
            self.cone((0, 0, z + .03), (0, 0, z + .22), r * 1.08, r * .85, "Hat", 12)
            self.cone((0, 0, z + .035), (0, 0, z + .085), r * 1.12, r * 1.1, "Red", 12)
        elif k == "bucket":
            self.cone((0, 0, z - .06), (0, 0, z + .04), r * 1.5, r * 1.08, "Hat", 12)
            self.cone((0, 0, z + .04), (0, 0, z + .2), r * 1.08, r * .88, "Hat", 12)

    # ---- extras
    def x_apron(self):
        self.patch(-.2, .27, -48, 48, 1.17, "White", 4, 6)
        self.shell(.045, .075, 1.14, "Red", 1)
        self.patch(-.06, .02, -18, 18, 1.22, "Red", 1, 3)

    def x_bowtie(self):
        p = self.at(0, .345, 1.16)
        for s in (-1, 1):
            self.cone(p, p + Vector((s * .1, 0, 0)), .012, .055, "Black", 6, .6)
        self.ball(p, .025, "Black", sub=1)

    def x_tie(self):
        self.plate_on(0, .335, (.06, .04, .05), "Red")
        self.tube([self.at(0, .32, 1.1), self.at(0, .2, 1.12), self.at(0, .09, 1.12)], .03, "Red", 4)

    def x_moustache(self):
        for s in (-1, 1):
            self.tube([self.at(s * 2, .565, 1.12), self.at(s * 16, .56, 1.15), self.at(s * 32, .525, 1.15)], .032, "Hair", 5)

    def x_glasses(self):
        for s in (-1, 1):
            c, r = self.eye_pos(s)
            pts = [c + Vector((math.cos(a) * r * .98, -r * .72, math.sin(a) * r * .98)) for a in [i * math.pi / 12 for i in range(25)]]
            self.tube(pts, .016, "Black", 4)
            self.tube([c + Vector((s * r * .98, -r * .7, 0)), self.at(s * 80, .75, 1.04)], .013, "Black", 4)

    def x_sunglasses(self):
        for s in (-1, 1):
            c, r = self.eye_pos(s)
            self.box(c + Vector((0, -r * .98, 0)), (r * 2.0, .07, r * 1.8), "Black", 0, s * 4)
            self.tube([c + Vector((s * r * .85, -r * .95, r * .3)), self.at(s * 85, .76, 1.05)], .016, "Black", 4)

    def x_lashes(self):
        for s in (-1, 1):
            c, r = self.eye_pos(s)
            for a in (25, 50, 75):
                d = Vector((s * math.cos(math.radians(a)), -.35, math.sin(math.radians(a)))).normalized()
                self.cone(c + d * r * .95, c + d * r * 1.42, .016, .003, "Black", 4)

    def x_pearls(self):
        for i in range(13):
            a = -84 + i * 14
            self.ball(self.at(a, .345 - .05 * math.cos(math.radians(a)), 1.1), .026, "White", sub=1)

    def x_bow(self):
        p = Vector((.1, -.06, self.z(1) + .03))
        for s in (-1, 1):
            self.cone(p, p + Vector((s * .13, 0, .04)), .015, .075, "Red", 6, .6)
        self.ball(p, .035, "Red", sub=1)


CAST = [
    # staff
    Fish("Waiter", "9C8A4E", "D9CC98", "polo", "E5484D", "FFFFFF", botc="33333F", belt="222222", hat="cap",
         extras=("apron", "bowtie"), lid=.45),
    Fish("Chef", "5E93A8", "B9DCE3", "chef", "F7F3E8", "E5484D", botc="46566B", hat="chef", hatc="F7F3E8", hairc="2B2320",
         extras=("apron", "moustache"), w=1.12, belly=.07, h=.94, leg=.85, lid=.25, tilt=16, shoes="2B2B33"),
    # guests
    Fish("Guest_Bare", "B08A3C", "EAD9A0", None, botc="3F5B7A", belt="222222", lid=.55, frown=1.25),
    Fish("Guest_Tourist", "E58A6B", "FFD2B8", "hawaii", "2BB3A3", "FFE08A", "shorts", "E8D3A2", hat="straw", hatc="E6C36A",
         extras=("sunglasses",), w=1.1, belly=.1, h=.95, leg=.85),
    Fish("Guest_Granny", "A79BC4", "DDD5F0", "dress", "7A5AA6", bottom="skirt", botc="7A5AA6", hair="bob", hairc="E9E9EE",
         extras=("glasses", "pearls"), h=.86, leg=.78, w=1.02, lid=.3, tilt=-14, shoes="4A3560"),
    Fish("Guest_Punk", "6FA55A", "CBE59A", "tank", "2A2A33", botc="2F3A55", belt="D8D8E0", hair="mohawk", hairc="FF3D8B",
         dorsal="spiky", w=.9, h=1.06, leg=1.12, lid=.35, tilt=20, shoes="1E1E24"),
    Fish("Guest_Diva", "F08FA6", "FFD0DA", "dress", "E5384F", bottom="skirt", botc="E5384F", hair="long", hairc="F4C542",
         extras=("lashes", "bow"), w=.9, leg=1.1, lid=.55, shoes="E5384F", frown=.5),
    Fish("Guest_Business", "7F93A3", "C9D6DE", "suit", "34405A", botc="34405A", belt="1E1E24", hair="bald", hairc="5A4636",
         extras=("tie", "glasses"), h=1.05, lid=.4, tilt=-10, shoes="1E1E24", frown=1.4),
    Fish("Guest_Surfer", "E8A93C", "FFE3A0", None, bottom="shorts", botc="3E7BD6", hair="slick", hairc="F3DC8C",
         dorsal="spiky", w=.94, leg=1.05, lid=.2, frown=-1.8),
    Fish("Guest_Teen", "57B3A0", "BFEBDD", "hoodie", "FF8C3B", "E06F1F", botc="4A5568", hair="afro", hairc="3A2418",
         w=.92, h=.92, leg=.92, eye=1.08, lid=.3, shoes="F7F3E8"),
    Fish("Guest_Kid", "FFB84D", "FFE6B0", "stripes", "3E7BD6", "FFFFFF", "shorts", "E5484D", hair="pigtails", hairc="8A4B2A",
         h=.66, leg=.55, w=.82, eye=1.05, frown=-1.6, dorsal="low"),
    Fish("Guest_Fisher", "8C6B52", "D8BFA3", "stripes", "F7F3E8", "2F5D8C", botc="C9A24B", belt="5B3A22", hat="bucket",
         hatc="6B8F4E", hairc="D9D3C7", extras=("moustache",), w=1.04, belly=.05, lid=.35, shoes="3F6B3A"),
]

built = []
for fish in CAST:
    objs = fish.build()
    built.append(objs)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, fish.name + ".fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", bake_anim=False)
    print(f"MODEL {fish.name}: {len(objs)} parts, {sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)} tris")

# ---- previews
scene = bpy.context.scene
for i, objs in enumerate(built):
    objs[0].location = ((i % 6 - 2.5) * 1.35, 0, -(i // 6) * 2.75)
for row in (0, 1):  # a floor strip under each row
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, -row * 2.75 - .05))
    bpy.context.object.scale = (8.6, 1.6, .1)
    bpy.context.object.data.materials.append(material("Floor", "F0D9A0"))
world = bpy.data.worlds.new("World")
scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value, bg.inputs[1].default_value = (.55, .8, 1, 1), .75
bpy.ops.object.light_add(type="SUN", rotation=(math.radians(50), 0, math.radians(-25)))
bpy.context.object.data.energy = 2.5
bpy.ops.object.camera_add(location=(0, -20, .6))
cam = bpy.context.object
cam.rotation_euler = (Vector((0, 0, -.2)) - cam.location).to_track_quat("-Z", "Y").to_euler()
cam.data.type, cam.data.ortho_scale = "ORTHO", 9.2
scene.camera = cam
scene.render.engine = "CYCLES"
scene.cycles.device, scene.cycles.samples = "CPU", 24
scene.render.threads_mode, scene.render.threads = "FIXED", max(1, (os.cpu_count() or 4) // 2)
scene.view_settings.view_transform = "Standard"
scene.render.resolution_x, scene.render.resolution_y = 1800, 1150
for view, angle in (("front", -28), ("back", 145)):
    for objs in built:
        objs[0].rotation_euler.z = math.radians(angle)
    scene.render.filepath = os.path.join(PREVIEW, f"characters_{view}.png")
    bpy.ops.render.render(write_still=True)
print("DONE", len(built), "characters")
