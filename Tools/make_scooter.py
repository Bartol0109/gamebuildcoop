"""Matte Mediterranean low-poly scooter ("romobil") for Beach Market & island riding.

Usage: blender -b --factory-startup --python-exit-code 1 -P Tools/make_scooter.py -- Assets/Models
Front faces +Y in Blender (+Z in Unity after FBX export). Ground contact at Z = 0.0.
"""
import math
import os
import sys
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "Models")
os.makedirs(OUT, exist_ok=True)

PALETTE = {
    "FrameTeal":   ("2BB3A3", 0.74, 0.06),
    "FrameTealDk": ("1F8E81", 0.78, 0.06),
    "Cream":       ("F4ECDC", 0.78, 0.00),
    "MetalDark":   ("2E3339", 0.76, 0.14),
    "MetalMid":    ("555D66", 0.72, 0.18),
    "Pewter":      ("B8C0C8", 0.68, 0.22),
    "Tire":        ("202227", 0.88, 0.00),
    "Grip":        ("272A30", 0.90, 0.00),
    "CoralRed":    ("E5484D", 0.74, 0.04),
    "Headlight":   ("FFF4D2", 0.40, 0.00),
    "DashScreen":  ("1A2428", 0.55, 0.05),
}

MATS = {}


def srgb_to_lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def get_mat(name):
    if name not in MATS:
        hx, rough, metal = PALETTE[name]
        r, g, b = (srgb_to_lin(int(hx[i:i + 2], 16) / 255.0) for i in (0, 2, 4))
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = (r, g, b, 1.0)
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Metallic"].default_value = metal
        if name == "Headlight":
            bsdf.inputs["Emission Color"].default_value = (1.0, 0.92, 0.72, 1.0)
            bsdf.inputs["Emission Strength"].default_value = 0.55
        MATS[name] = m
    return MATS[name]


class Builder:
    def __init__(self, name="Scooter"):
        self.bm = bmesh.new()
        self.mat_list = []
        self.mat_idx = {}
        self.name = name

    def _mi(self, mname):
        if mname not in self.mat_idx:
            self.mat_idx[mname] = len(self.mat_list)
            self.mat_list.append(get_mat(mname))
        return self.mat_idx[mname]

    def _xform(self, verts, pos, rot_deg):
        m = Matrix.Translation(pos) @ Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(self.bm, matrix=m, verts=verts)

    def box(self, pos, size, mat, rot=(0, 0, 0), bevel=0.0):
        before_v = set(self.bm.verts)
        before_f = set(self.bm.faces)
        res = bmesh.ops.create_cube(self.bm, size=1.0)
        verts = res["verts"]
        bmesh.ops.transform(self.bm, matrix=Matrix.Diagonal((size[0], size[1], size[2], 1.0)), verts=verts)
        if bevel > 0:
            edges = list({e for v in verts for e in v.link_edges})
            bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
        new_v = [v for v in self.bm.verts if v not in before_v]
        new_f = [f for f in self.bm.faces if f not in before_f]
        self._xform(new_v, pos, rot)
        mi = self._mi(mat)
        for f in new_f:
            f.material_index = mi

    def cyl(self, pos, r1, h, mat, r2=None, n=12, rot=(0, 0, 0)):
        before_f = set(self.bm.faces)
        res = bmesh.ops.create_cone(
            self.bm,
            cap_ends=True,
            cap_tris=False,
            segments=n,
            radius1=r1,
            radius2=r1 if r2 is None else r2,
            depth=h,
        )
        verts = res["verts"]
        faces = [f for f in self.bm.faces if f not in before_f]
        self._xform(verts, pos, rot)
        mi = self._mi(mat)
        for f in faces:
            f.material_index = mi

    def tube(self, p0, p1, r, mat, n=10, r1=None):
        v0, v1 = Vector(p0), Vector(p1)
        d = v1 - v0
        L = d.length
        if L < 1e-5:
            return
        mid = (v0 + v1) * 0.5
        q = Vector((0, 0, 1)).rotation_difference(d.normalized())
        e = q.to_euler("XYZ")
        self.cyl(mid, r, L, mat, r2=r if r1 is None else r1, n=n, rot=tuple(math.degrees(a) for a in e))

    def finish(self):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        for m in self.mat_list:
            mesh.materials.append(m)
        for p in mesh.polygons:
            p.use_smooth = False
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(obj)
        return obj


def build_scooter():
    b = Builder("Scooter")

    wheel_r = 0.105
    wheel_w = 0.058
    y_rear = -0.42
    y_front = 0.44

    # Wheels (rear & front)
    for wy in (y_rear, y_front):
        b.cyl((0, wy, wheel_r), wheel_r, wheel_w, "Tire", n=12, rot=(0, 90, 0))
        for sx in (-1, 1):
            b.cyl((sx * (wheel_w * 0.48), wy, wheel_r), wheel_r * 0.88, 0.012, "Tire", r2=wheel_r * 0.96, n=12, rot=(0, 90, 0))
        b.cyl((0, wy, wheel_r), wheel_r * 0.56, wheel_w + 0.008, "Pewter", n=10, rot=(0, 90, 0))
        b.cyl((0, wy, wheel_r), wheel_r * 0.30, wheel_w + 0.016, "FrameTeal", n=8, rot=(0, 90, 0))
        b.cyl((0, wy, wheel_r), wheel_r * 0.14, wheel_w + 0.026, "MetalDark", n=6, rot=(0, 90, 0))

    # Rear fork arms
    for sx in (-1, 1):
        b.box((sx * 0.052, -0.34, 0.105), (0.022, 0.20, 0.036), "MetalDark")
        b.cyl((sx * 0.064, y_rear, wheel_r), 0.016, 0.018, "CoralRed", n=6, rot=(0, 90, 0))

    # Standing deck
    deck_z = 0.108
    b.box((0, -0.02, deck_z - 0.020), (0.142, 0.56, 0.026), "MetalDark", bevel=0.006)
    b.box((0, -0.02, deck_z + 0.004), (0.168, 0.58, 0.030), "FrameTeal", bevel=0.008)
    for sx in (-1, 1):
        b.box((sx * 0.085, -0.02, deck_z + 0.004), (0.006, 0.46, 0.010), "Cream")
    b.box((0, -0.03, deck_z + 0.022), (0.136, 0.50, 0.009), "Grip", bevel=0.003)
    for i in range(-3, 4):
        b.box((0, -0.03 + i * 0.065, deck_z + 0.027), (0.112, 0.014, 0.004), "MetalDark")

    # Curved rear mudguard + coral taillight
    fender_pts = [
        (0, y_rear + 0.105, 0.175, -40),
        (0, y_rear + 0.045, 0.222, -12),
        (0, y_rear - 0.030, 0.225, 18),
        (0, y_rear - 0.092, 0.188, 48),
    ]
    for fx, fy, fz, fang in fender_pts:
        b.box((fx, fy, fz), (0.078, 0.082, 0.018), "FrameTealDk", rot=(fang, 0, 0), bevel=0.003)
    b.box((0, y_rear - 0.112, 0.168), (0.044, 0.022, 0.030), "CoralRed", rot=(48, 0, 0), bevel=0.003)

    # Neck gusset & folding clamp
    b.tube((0, 0.24, deck_z + 0.008), (0, 0.365, 0.275), 0.032, "FrameTeal", n=8, r1=0.028)
    b.cyl((0, 0.375, 0.305), 0.036, 0.065, "MetalMid", n=10, rot=(-14, 0, 0))
    b.box((0, 0.335, 0.305), (0.024, 0.045, 0.024), "CoralRed", rot=(-14, 0, 0), bevel=0.003)

    # Front fork & front fender
    b.box((0, 0.395, 0.255), (0.095, 0.044, 0.030), "MetalDark", rot=(-14, 0, 0), bevel=0.004)
    for sx in (-1, 1):
        b.tube((sx * 0.044, 0.398, 0.255), (sx * 0.044, y_front, wheel_r), 0.015, "MetalDark", n=8, r1=0.012)
        b.box((sx * 0.049, 0.420, 0.175), (0.006, 0.036, 0.012), "CoralRed", rot=(-14, 0, 0))
    b.box((0, y_front - 0.055, 0.215), (0.074, 0.105, 0.015), "FrameTealDk", rot=(-26, 0, 0), bevel=0.003)

    # Steering column / stem
    stem_top = Vector((0, 0.205, 1.045))
    b.tube((0, 0.378, 0.315), stem_top, 0.022, "MetalDark", n=10, r1=0.020)
    b.tube((0, 0.340, 0.470), (0, 0.245, 0.875), 0.0245, "FrameTeal", n=10, r1=0.0235)
    b.tube((0, 0.253, 0.840), (0, 0.242, 0.885), 0.0255, "Cream", n=10)

    # T-bar handlebar, dash pod, headlight, grips, brake lever, bell, throttle
    bar_y, bar_z = stem_top.y, stem_top.z + 0.012
    b.box((0, bar_y, bar_z + 0.005), (0.078, 0.072, 0.046), "MetalDark", rot=(-10, 0, 0), bevel=0.006)
    b.box((0, bar_y - 0.004, bar_z + 0.028), (0.048, 0.046, 0.008), "DashScreen", rot=(-10, 0, 0))
    b.cyl((0, bar_y + 0.040, bar_z + 0.002), 0.019, 0.020, "Headlight", n=10, rot=(82, 0, 0))
    b.cyl((0, bar_y, bar_z), 0.014, 0.45, "MetalDark", n=10, rot=(0, 90, 0))
    for sx in (-1, 1):
        b.cyl((sx * 0.168, bar_y, bar_z), 0.0195, 0.125, "Grip", n=10, rot=(0, 90, 0))
        b.cyl((sx * 0.232, bar_y, bar_z), 0.019, 0.012, "FrameTeal", n=10, rot=(0, 90, 0))
    b.box((-0.115, bar_y + 0.036, bar_z - 0.008), (0.078, 0.016, 0.010), "MetalMid", rot=(0, 0, -14))
    b.cyl((-0.075, bar_y + 0.006, bar_z + 0.026), 0.016, 0.014, "CoralRed", n=10)
    b.box((0.088, bar_y - 0.018, bar_z - 0.006), (0.024, 0.026, 0.014), "FrameTeal", bevel=0.002)

    # Side kickstand
    b.tube((-0.076, -0.14, deck_z - 0.022), (-0.155, -0.22, 0.008), 0.009, "MetalDark", n=6, r1=0.008)
    b.cyl((-0.158, -0.224, 0.006), 0.015, 0.012, "Grip", n=8)

    return b.finish()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    obj = build_scooter()
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    out_fbx = os.path.join(OUT, "Scooter.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        mesh_smooth_type="FACE",
        bake_anim=False,
    )
    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    print(f"EXPORTED {out_fbx} ({tris} tris)")


if __name__ == "__main__":
    main()
