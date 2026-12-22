"""Builds a genuinely smooth, glossy 6-panel colorful beach ball (Assets/Models/BeachBall.fbx).

Usage:
  blender -b --factory-startup --python-exit-code 1 -P make_beach_ball.py -- <fbx_path> [--preview <png_path>]

Matches original BeachBall.fbx exactly:
  Object name: 'BeachBall'
  Radius: 0.30m (diameter 0.60m), centered at (0, 0, 0.30) so bottom rests flush on Z = 0.000.
  Smooth normals (36 x 20 UV sphere, use_smooth = True) with classic 6-panel White/Red/Blue/Yellow + white polar caps.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

COLORS = {
    "White":  ("FAF8F2", 0.22, 0.02),
    "Red":    ("EA433D", 0.22, 0.02),
    "Blue":   ("2F7BE0", 0.22, 0.02),
    "Yellow": ("FFC928", 0.22, 0.02),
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


def build_beach_ball():
    bm = bmesh.new()
    # 36 segments (divisible by 6 panels: 6 segments per panel!) x 20 rings -> silky smooth
    bmesh.ops.create_uvsphere(bm, u_segments=36, v_segments=20, radius=0.30)
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((0.0, 0.0, 0.30)))

    me = bpy.data.meshes.new("BeachBall")
    bm.to_mesh(me)
    bm.free()

    # Materials order: White, Red, Yellow, Blue
    mat_names = ["White", "Red", "Yellow", "Blue"]
    for cname in mat_names:
        me.materials.append(get_mat(cname))

    # Classic 6-panel pattern: White, Red, White, Blue, White, Yellow + white polar caps
    panel_mats = [0, 1, 0, 3, 0, 2]
    center = Vector((0.0, 0.0, 0.30))

    for poly in me.polygons:
        poly.use_smooth = True
        rel = poly.center - center
        # Polar caps (top & bottom ~22 degrees from pole)
        if abs(rel.z) > 0.30 * math.cos(math.radians(22)):
            poly.material_index = 0  # White polar cap
        else:
            ang = math.atan2(rel.y, rel.x) + math.pi  # 0..2*pi
            panel = int((ang / (2.0 * math.pi)) * 6.0) % 6
            poly.material_index = panel_mats[panel]

    obj = bpy.data.objects.new("BeachBall", me)
    bpy.context.collection.objects.link(obj)
    return obj


def export_ball(fbx_path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    obj = build_beach_ball()
    bpy.context.view_layer.update()

    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    pts = [obj.matrix_world @ Vector(b) for b in obj.bound_box]
    xs, ys, zs = [p.x for p in pts], [p.y for p in pts], [p.z for p in pts]

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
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
        f"EXPORTED BeachBall ({tris} tris) | "
        f"X=[{min(xs):.3f},{max(xs):.3f}] Y=[{min(ys):.3f},{max(ys):.3f}] Z=[{min(zs):.3f},{max(zs):.3f}]"
    )


def render_preview(png_path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    scene = bpy.context.scene
    ball = build_beach_ball()
    # Slight playful tilt so the white polar cap + colorful panels are clearly visible
    ball.rotation_euler = (math.radians(22), math.radians(-18), math.radians(15))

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
            bg.inputs["Strength"].default_value = 0.9

    sun_data = bpy.data.lights.new("Sun", type="SUN")
    sun_data.energy = 3.5
    sun = bpy.data.objects.new("Sun", sun_data)
    bpy.context.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(42), math.radians(15), math.radians(-35))

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 50.0
    cam = bpy.data.objects.new("Cam", cam_data)
    bpy.context.collection.objects.link(cam)
    cam.location = Vector((0.75, -1.05, 0.72))
    cam.rotation_euler = (Vector((0.0, 0.0, 0.30)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam

    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            scene.render.engine = eng
            break
        except Exception:
            pass
    scene.render.resolution_x = 1000
    scene.render.resolution_y = 800
    scene.render.filepath = png_path
    scene.render.image_settings.file_format = "PNG"
    bpy.ops.render.render(write_still=True)
    print(f"PREVIEW SAVED: {png_path}")


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not argv:
        sys.exit(1)
    export_ball(os.path.abspath(argv[0]))
    if "--preview" in argv:
        p_idx = argv.index("--preview") + 1
        render_preview(os.path.abspath(argv[p_idx]))
