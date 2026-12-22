"""Builds a cute articulated low-poly red beach crab (Assets/Models/Crab.fbx).

Usage:
  blender -b --factory-startup --python-exit-code 1 -P make_crab.py -- <fbx_path> [--preview <png_path>]

Coordinates match Tools/make_models.py:
  -Y = front (eyes & claws), +Z = up, legs rest flush on Z = 0.000.
  Exported with axis_forward='-Z', axis_up='Y' so Unity +Z is front and +Y is up.
  Articulated child parts (each with its pivot at its joint):
    Body, LegsA, LegsB, ClawL, ClawR, EyeL, EyeR
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

COLORS = {
    "ShellRed":    ("E83D38", 0.34, 0.04),
    "ShellDark":   ("B82624", 0.38, 0.04),
    "BellyCoral":  ("F59373", 0.50, 0.00),
    "ClawOrange":  ("F25C2A", 0.32, 0.04),
    "ClawTip":     ("FFF1DC", 0.35, 0.00),
    "EyeWhite":    ("FAF8F5", 0.25, 0.00),
    "EyePupil":    ("1A1A20", 0.12, 0.10),
}

MATS = {}


def get_mat(name):
    if name not in MATS:
        hex_col, rough, metal = COLORS[name]
        rgb = [int(hex_col[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
        lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb]
        m = bpy.data.materials.new(name)
        m.diffuse_color = (*lin, 1.0)
        if m.node_tree:
            bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if bsdf:
                bsdf.inputs["Base Color"].default_value = (*lin, 1.0)
                bsdf.inputs["Roughness"].default_value = rough
                bsdf.inputs["Metallic"].default_value = metal
        MATS[name] = m
    return MATS[name]


class PartBuilder:
    """Builds one articulated child mesh in local space around its joint pivot."""

    def __init__(self, name, pivot):
        self.name = name
        self.pivot = Vector(pivot)
        self.v = []
        self.f = []
        self.c = []

    def add(self, verts, faces, color):
        n = len(self.v)
        self.v.extend(Vector(p) - self.pivot for p in verts)
        self.f.extend([[i + n for i in face] for face in faces])
        if isinstance(color, list):
            self.c.extend(color)
        else:
            self.c.extend([color] * len(faces))

    def icosphere(self, center, radius, scale=(1, 1, 1), sub=1, color="ShellRed", rot=(0, 0, 0)):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=radius)
        m = Matrix.Translation(Vector(center))
        for axis, ang in zip("ZYX", reversed(rot)):
            if ang:
                m = m @ Matrix.Rotation(math.radians(ang), 4, axis)
        s_mat = Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
        xform = m @ s_mat
        verts = [xform @ v.co for v in bm.verts]
        faces = [[v.index for v in f.verts] for f in bm.faces]
        bm.free()
        self.add(verts, faces, color)

    def tapered_seg(self, p0, p1, r0, r1, segs=6, color="ShellRed"):
        """Tapered low-poly tube segment from world point p0 to p1."""
        a, b = Vector(p0), Vector(p1)
        d = (b - a).normalized()
        up_ref = Vector((0, 0, 1)) if abs(d.z) < 0.92 else Vector((0, 1, 0))
        u = d.cross(up_ref).normalized()
        v = d.cross(u).normalized()
        v0 = [a + (u * math.cos(2 * math.pi * i / segs) + v * math.sin(2 * math.pi * i / segs)) * r0 for i in range(segs)]
        v1 = [b + (u * math.cos(2 * math.pi * i / segs) + v * math.sin(2 * math.pi * i / segs)) * r1 for i in range(segs)]
        faces = [list(reversed(range(segs))), list(range(segs, 2 * segs))]
        for i in range(segs):
            j = (i + 1) % segs
            faces.append([i, j, segs + j, segs + i])
        self.add(v0 + v1, faces, color)

    def to_object(self):
        used = list(dict.fromkeys(self.c))
        me = bpy.data.meshes.new(self.name)
        me.from_pydata(self.v, [], self.f)
        for cname in used:
            me.materials.append(get_mat(cname))
        for poly, cname in zip(me.polygons, self.c):
            poly.material_index = used.index(cname)

        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        bm.to_mesh(me)
        bm.free()

        for p in me.polygons:
            p.use_smooth = False

        obj = bpy.data.objects.new(self.name, me)
        obj.location = self.pivot
        bpy.context.collection.objects.link(obj)
        return obj


def build_crab_parts():
    """Creates all 7 articulated child objects of the cute low-poly red beach crab."""
    objs = []

    # 1. BODY (pivot at center of carapace)
    body = PartBuilder("Body", (0.0, 0.0, 0.135))
    # Main domed carapace shell (wider than deep, cute chubby low-poly silhouette)
    body.icosphere((0.0, 0.01, 0.155), 0.175, scale=(1.32, 0.96, 0.56), sub=2, color="ShellRed")
    # Darker top shell ridge accent
    body.icosphere((0.0, 0.02, 0.210), 0.125, scale=(1.15, 0.80, 0.28), sub=1, color="ShellDark")
    # Warm coral-cream underbelly
    body.icosphere((0.0, 0.00, 0.105), 0.150, scale=(1.18, 0.88, 0.36), sub=1, color="BellyCoral")
    # Cute little side carapace bumps/points
    for s in (-1.0, 1.0):
        body.icosphere((s * 0.21, -0.04, 0.150), 0.036, scale=(1.2, 0.9, 0.7), sub=1, color="ShellRed")
        body.icosphere((s * 0.19, 0.06, 0.150), 0.032, scale=(1.1, 0.9, 0.7), sub=1, color="ShellRed")
    objs.append(body.to_object())

    # 2. EYES (EyeL at +X, EyeR at -X — facing -Y front)
    for name, s in (("EyeL", 1.0), ("EyeR", -1.0)):
        eye = PartBuilder(name, (s * 0.072, -0.105, 0.205))
        # Slightly outward-tilted eyestalk
        eye.tapered_seg((s * 0.072, -0.105, 0.200), (s * 0.085, -0.120, 0.295), 0.019, 0.015, segs=6, color="ShellRed")
        # Big cute white eyeball
        eye.icosphere((s * 0.085, -0.125, 0.318), 0.044, scale=(1.0, 1.0, 1.05), sub=2, color="EyeWhite")
        # Glossy black pupil facing forward (-Y)
        eye.icosphere((s * 0.085, -0.160, 0.320), 0.022, scale=(0.95, 0.65, 1.0), sub=1, color="EyePupil")
        objs.append(eye.to_object())

    # 3. CLAWS (ClawL at +X, ClawR at -X — articulated at shoulder joint)
    for name, s in (("ClawL", 1.0), ("ClawR", -1.0)):
        claw = PartBuilder(name, (s * 0.175, -0.095, 0.145))
        # Upper arm + forearm reaching forward & out
        claw.tapered_seg((s * 0.175, -0.095, 0.145), (s * 0.275, -0.155, 0.160), 0.028, 0.024, segs=6, color="ShellRed")
        claw.tapered_seg((s * 0.275, -0.155, 0.160), (s * 0.285, -0.245, 0.195), 0.026, 0.036, segs=6, color="ClawOrange")
        # Chunky pincer palm
        claw.icosphere((s * 0.275, -0.285, 0.215), 0.068, scale=(0.85, 1.25, 0.85), sub=1, color="ClawOrange", rot=(8, 0, s * -18))
        # Upper & lower pincer tips (curving inward with cute gap between them!)
        claw.tapered_seg((s * 0.280, -0.310, 0.240), (s * 0.210, -0.375, 0.258), 0.026, 0.011, segs=6, color="ClawOrange")
        claw.tapered_seg((s * 0.275, -0.310, 0.190), (s * 0.215, -0.365, 0.198), 0.022, 0.010, segs=6, color="ClawTip")
        objs.append(claw.to_object())

    # 4. ALTERNATING TRIPOD LEGS (LegsA & LegsB — resting cleanly on Z = 0.000!)
    # 3 legs per side: front (y=-0.04), mid (y=+0.03), back (y=+0.10)
    leg_defs = [
        # (group, side, y_hip, y_knee, y_foot, x_hip, x_knee, x_foot)
        ("LegsA",  1.0, -0.04, -0.06, -0.08, 0.18, 0.30, 0.36),  # Front-Left
        ("LegsB", -1.0, -0.04, -0.06, -0.08, 0.18, 0.30, 0.36),  # Front-Right
        ("LegsB",  1.0,  0.03,  0.04,  0.05, 0.19, 0.32, 0.39),  # Mid-Left
        ("LegsA", -1.0,  0.03,  0.04,  0.05, 0.19, 0.32, 0.39),  # Mid-Right
        ("LegsA",  1.0,  0.10,  0.14,  0.18, 0.17, 0.28, 0.34),  # Back-Left
        ("LegsB", -1.0,  0.10,  0.14,  0.18, 0.17, 0.28, 0.34),  # Back-Right
    ]
    builders = {
        "LegsA": PartBuilder("LegsA", (0.0, 0.02, 0.115)),
        "LegsB": PartBuilder("LegsB", (0.0, 0.02, 0.115)),
    }
    for grp, s, yh, yk, yf, xh, xk, xf in leg_defs:
        b = builders[grp]
        hip = (s * xh, yh, 0.125)
        knee = (s * xk, yk, 0.148)
        foot = (s * xf, yf, 0.008)  # radius 0.008 at foot tip -> touches exact Z = 0.000!
        b.tapered_seg(hip, knee, 0.022, 0.018, segs=5, color="ShellRed")
        b.tapered_seg(knee, foot, 0.018, 0.008, segs=5, color="ShellDark")

    objs.append(builders["LegsA"].to_object())
    objs.append(builders["LegsB"].to_object())
    return objs


def export_crab(fbx_path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    objs = build_crab_parts()

    all_pts = [o.matrix_world @ Vector(b) for o in objs for b in o.bound_box]
    xs = [p.x for p in all_pts]
    ys = [p.y for p in all_pts]
    zs = [p.z for p in all_pts]
    tris = sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)

    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    os.makedirs(os.path.dirname(os.path.abspath(fbx_path)), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        mesh_smooth_type="FACE",
        bake_anim=False,
    )
    print(
        f"EXPORTED Crab ({len(objs)} parts, {tris} tris) | "
        f"X=[{min(xs):.3f},{max(xs):.3f}] ({max(xs)-min(xs):.3f}m) "
        f"Y=[{min(ys):.3f},{max(ys):.3f}] ({max(ys)-min(ys):.3f}m) "
        f"Z=[{min(zs):.3f},{max(zs):.3f}] ({max(zs)-min(zs):.3f}m)"
    )


def render_preview(png_path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    scene = bpy.context.scene
    build_crab_parts()

    # Warm beach sand ground
    bpy.ops.mesh.primitive_plane_add(size=10.0, location=(0.0, 0.0, 0.0))
    sand = bpy.context.active_object
    sm = bpy.data.materials.new("Sand")
    if sm.node_tree:
        bsdf = next((n for n in sm.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (0.85, 0.72, 0.45, 1.0)
            bsdf.inputs["Roughness"].default_value = 0.90
    sand.data.materials.append(sm)

    world = bpy.data.worlds.new("Sky")
    scene.world = world
    if world.node_tree:
        bg = world.node_tree.nodes.get("Background")
        if bg:
            bg.inputs["Color"].default_value = (0.45, 0.75, 0.96, 1.0)
            bg.inputs["Strength"].default_value = 0.85

    sun_data = bpy.data.lights.new("Sun", type="SUN")
    sun_data.energy = 3.5
    sun = bpy.data.objects.new("Sun", sun_data)
    bpy.context.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(45), math.radians(15), math.radians(-30))

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 48.0
    cam = bpy.data.objects.new("Cam", cam_data)
    bpy.context.collection.objects.link(cam)
    cam.location = Vector((0.58, -1.10, 0.56))
    cam.rotation_euler = (Vector((0.0, -0.06, 0.16)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam

    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            scene.render.engine = eng
            break
        except Exception:
            pass
    scene.render.resolution_x = 1200
    scene.render.resolution_y = 800
    scene.render.filepath = png_path
    scene.render.image_settings.file_format = "PNG"
    bpy.ops.render.render(write_still=True)
    print(f"PREVIEW SAVED: {png_path}")


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not argv:
        sys.exit(1)
    export_crab(os.path.abspath(argv[0]))
    if "--preview" in argv:
        p_idx = argv.index("--preview") + 1
        render_preview(os.path.abspath(argv[p_idx]))
