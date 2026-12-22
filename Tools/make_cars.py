"""Builds stylized low-poly Mediterranean compact hatchback cars (CarBlue, CarRed, CarWhite).

Usage:
  blender -b --factory-startup --python-exit-code 1 -P make_cars.py -- <fbx_dir>
  blender -b --factory-startup --python-exit-code 1 -P make_cars.py -- <fbx_dir> --preview <png_path>

Coordinates before export match Tools/make_map.py:
  X = width (symmetric), +Y = front, -Y = rear, +Z = up, ground at Z = 0.
  Bounding box matches the original cars (~1.82m wide x 4.15m long x 1.50m tall, wheelbase 2.50m).
  Export rotates 180 deg around Z and exports FBX with axis_forward='-Z', axis_up='Y' so Unity +Z is front.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

COLORS = {
    # Body paints (exact project palette hexes)
    "Car": ("3E7BD6", 0.30, 0.10),
    "Red": ("E5484D", 0.30, 0.10),
    "White": ("F7F3E8", 0.32, 0.06),
    # Car details
    "GlassDark": ("223242", 0.14, 0.12),
    "Tire": ("222429", 0.88, 0.0),
    "TrimDark": ("30343C", 0.68, 0.05),
    "GrilleDark": ("191B20", 0.80, 0.05),
    "RimSilver": ("CBD3DB", 0.26, 0.55),
    "Chrome": ("E0E6EC", 0.18, 0.75),
    "Headlight": ("FFF6DC", 0.15, 0.05),
    "Indicator": ("F5A623", 0.25, 0.0),
    "Taillight": ("D93638", 0.22, 0.0),
    "ReverseLight": ("EEF2F5", 0.20, 0.0),
    "PlateWhite": ("F2F2EC", 0.65, 0.0),
    "PlateBlue": ("2554A8", 0.55, 0.0),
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


class MeshBuilder:
    """Builds clean closed low-poly solids with per-face material assignment."""

    def __init__(self):
        self.v = []
        self.f = []
        self.c = []

    def add(self, verts, faces, color):
        n = len(self.v)
        self.v.extend(Vector(p) for p in verts)
        self.f.extend([[i + n for i in face] for face in faces])
        if isinstance(color, list):
            self.c.extend(color)
        else:
            self.c.extend([color] * len(faces))

    def box(self, center, size, color, rot=(0.0, 0.0, 0.0)):
        m = Matrix.Translation(Vector(center))
        for axis, ang in zip("ZYX", reversed(rot)):
            if ang:
                m = m @ Matrix.Rotation(math.radians(ang), 4, axis)
        hx, hy, hz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
        pts = [
            m @ Vector(p)
            for p in (
                (-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
                (-hx, -hy, hz),  (hx, -hy, hz),  (hx, hy, hz),  (-hx, hy, hz),
            )
        ]
        faces = [
            (0, 3, 2, 1), (4, 5, 6, 7),
            (0, 1, 5, 4), (1, 2, 6, 5),
            (2, 3, 7, 6), (3, 0, 4, 7),
        ]
        self.add(pts, faces, color)

    def tapered_box(self, p0, p1, w0, h0, w1, h1, color):
        """Extruded beam from 3D point p0 (width w0, height h0) to p1 (w1, h1)."""
        a, b = Vector(p0), Vector(p1)
        d = (b - a).normalized()
        up_ref = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((0, 1, 0))
        right = d.cross(up_ref).normalized()
        up = right.cross(d).normalized()
        pts = []
        for c, hw, hh in ((a, w0 * 0.5, h0 * 0.5), (b, w1 * 0.5, h1 * 0.5)):
            pts.extend([
                c - right * hw - up * hh,
                c + right * hw - up * hh,
                c + right * hw + up * hh,
                c - right * hw + up * hh,
            ])
        faces = [
            (0, 3, 2, 1), (4, 5, 6, 7),
            (0, 1, 5, 4), (1, 2, 6, 5),
            (2, 3, 7, 6), (3, 0, 4, 7),
        ]
        self.add(pts, faces, color)

    def quad_prism(self, quad0, quad1, color):
        """Closed hexahedron connecting 4-vertex quad0 to 4-vertex quad1 (clean mitered pillars!)."""
        pts = list(quad0) + list(quad1)
        faces = [
            (0, 3, 2, 1), (4, 5, 6, 7),
            (0, 1, 5, 4), (1, 2, 6, 5),
            (2, 3, 7, 6), (3, 0, 4, 7),
        ]
        self.add(pts, faces, color)

    def loft(self, rings, color, cap_start=True, cap_end=True, face_colors=None):
        """Loft through a list of closed vertex rings (all same length)."""
        m = len(rings[0])
        base = len(self.v)
        for ring in rings:
            self.v.extend(Vector(p) for p in ring)
        for r in range(len(rings) - 1):
            for i in range(m):
                j = (i + 1) % m
                v0 = base + r * m + i
                v1 = base + r * m + j
                v2 = base + (r + 1) * m + j
                v3 = base + (r + 1) * m + i
                self.f.append([v0, v1, v2, v3])
                fc = face_colors(r, i) if face_colors else color
                self.c.append(fc)
        if cap_start:
            self.f.append([base + i for i in reversed(range(m))])
            self.c.append(color)
        if cap_end:
            end_base = base + (len(rings) - 1) * m
            self.f.append([end_base + i for i in range(m)])
            self.c.append(color)

    def wheel(self, x_center, y_center, z_center, side_sign, solid_builder, deco_builder):
        """Builds a detailed low-poly tire (solid) and 5-spoke recessed alloy rim (deco).
        16 segments aligned so a flat tread patch rests flush on Z = 0.000!
        """
        segs = 16
        ang_off = math.pi / segs  # flat bottom tread parallel to ground
        cos_half = math.cos(ang_off)
        r_outer = z_center / cos_half  # guarantees exact bottom z = 0.000
        r_tread = r_outer * 0.962
        r_rim = 0.214
        w_half = 0.105
        w_tread = 0.082

        profile = [
            (-w_half, r_rim),
            (-w_half, r_tread),
            (-w_tread, r_outer),
            (w_tread, r_outer),
            (w_half, r_tread),
            (w_half, r_rim),
            (w_half * 0.72, r_rim - 0.015),
            (-w_half * 0.72, r_rim - 0.015),
        ]
        rings = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs + ang_off
            cy, cz = math.cos(ang), math.sin(ang)
            rings.append([
                (x_center + side_sign * ax, y_center + cy * rad, z_center + cz * rad)
                for ax, rad in profile
            ])
        rings.append(rings[0])
        solid_builder.loft(rings, "Tire", cap_start=False, cap_end=False)

        # Recessed alloy rim barrel
        rim_prof = [
            (-w_half * 0.55, r_rim - 0.010),
            (w_half * 0.76, r_rim - 0.010),
            (w_half * 0.88, r_rim + 0.004),
            (w_half * 0.88, r_rim - 0.022),
            (w_half * 0.35, r_rim - 0.030),
            (-w_half * 0.55, r_rim - 0.030),
        ]
        rim_rings = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs + ang_off
            cy, cz = math.cos(ang), math.sin(ang)
            rim_rings.append([
                (x_center + side_sign * ax, y_center + cy * rad, z_center + cz * rad)
                for ax, rad in rim_prof
            ])
        rim_rings.append(rim_rings[0])
        deco_builder.loft(rim_rings, "RimSilver", cap_start=False, cap_end=False)

        # Solid dark inner brake drum / shadow disc right behind the spokes (blocks any body paint peeking through!)
        self._cyl_x(deco_builder, x_center + side_sign * (w_half * 0.25), y_center, z_center, r_rim - 0.012, 0.09, 14, "GrilleDark")

        # Center hub cap + lug cap
        self._cyl_x(deco_builder, x_center + side_sign * (w_half * 0.62), y_center, z_center, 0.056, 0.042, 10, "RimSilver")
        self._cyl_x(deco_builder, x_center + side_sign * (w_half * 0.78), y_center, z_center, 0.025, 0.018, 8, "TrimDark")

        # 5 sculpted spokes radiating from hub to outer rim lip
        for k in range(5):
            ang = 2.0 * math.pi * k / 5.0 + 0.22
            p0 = (
                x_center + side_sign * (w_half * 0.64),
                y_center + math.cos(ang) * 0.042,
                z_center + math.sin(ang) * 0.042,
            )
            p1 = (
                x_center + side_sign * (w_half * 0.70),
                y_center + math.cos(ang) * (r_rim - 0.020),
                z_center + math.sin(ang) * (r_rim - 0.020),
            )
            deco_builder.tapered_box(p0, p1, 0.036, 0.026, 0.045, 0.024, "RimSilver")

    @staticmethod
    def _cyl_x(builder, cx, cy, cz, radius, length, segs, color):
        hx = length * 0.5
        v0 = [(cx - hx, cy + math.cos(2 * math.pi * i / segs) * radius, cz + math.sin(2 * math.pi * i / segs) * radius) for i in range(segs)]
        v1 = [(cx + hx, cy + math.cos(2 * math.pi * i / segs) * radius, cz + math.sin(2 * math.pi * i / segs) * radius) for i in range(segs)]
        faces = [list(reversed(range(segs))), list(range(segs, 2 * segs))]
        for i in range(segs):
            j = (i + 1) % segs
            faces.append([i, j, segs + j, segs + i])
        builder.add(v0 + v1, faces, color)


def make_body_ring(y, z_bot, z_mid, z_top, w_bot, w_mid, w_top, crown=0.022):
    """7-point symmetric automotive cross-section ring at station y."""
    return [
        (-w_bot, y, z_bot),
        (w_bot,  y, z_bot),
        (w_mid,  y, z_mid),
        (w_top,  y, z_top),
        (0.0,    y, z_top + crown),
        (-w_top, y, z_top),
        (-w_mid, y, z_mid),
    ]


def build_car(body_color):
    """Constructs (solid, deco) MeshBuilders for a stylized low-poly compact hatchback."""
    s = MeshBuilder()
    d = MeshBuilder()

    # ================================================================
    # 1. SCULPTED LOWER BODY (lofted from rear y=-1.98 to front y=+2.00)
    # ================================================================
    body_stations = [
        (-1.98, 0.36, 0.62, 0.94, 0.66, 0.75, 0.72, 0.015),  # Rear tail
        (-1.86, 0.31, 0.62, 0.96, 0.72, 0.80, 0.77, 0.020),  # Rear corners
        (-1.55, 0.28, 0.60, 0.96, 0.74, 0.815, 0.785, 0.020),  # Behind rear arch
        (-0.90, 0.27, 0.59, 0.95, 0.75, 0.815, 0.785, 0.020),  # Front of rear arch
        (0.00,  0.27, 0.58, 0.94, 0.75, 0.815, 0.785, 0.020),  # Mid doors
        (0.92,  0.27, 0.58, 0.92, 0.75, 0.815, 0.775, 0.028),  # Base of windshield / cowl
        (1.48,  0.28, 0.57, 0.84, 0.74, 0.805, 0.755, 0.030),  # Mid hood
        (1.86,  0.30, 0.55, 0.76, 0.70, 0.775, 0.715, 0.024),  # Front corners
        (2.00,  0.34, 0.54, 0.71, 0.64, 0.715, 0.660, 0.016),  # Front nose
    ]
    rings = [make_body_ring(*st) for st in body_stations]
    s.loft(rings, body_color, cap_start=True, cap_end=True)

    # Subtle sleek hood contour (smoothly blended, not stepped)
    hood_rings = [
        [(-0.48, 0.95, 0.925), (0.48, 0.95, 0.925), (0.36, 0.95, 0.946), (-0.36, 0.95, 0.946)],
        [(-0.44, 1.48, 0.845), (0.44, 1.48, 0.845), (0.32, 1.48, 0.866), (-0.32, 1.48, 0.866)],
        [(-0.36, 1.88, 0.755), (0.36, 1.88, 0.755), (0.26, 1.88, 0.772), (-0.26, 1.88, 0.772)],
    ]
    d.loft(hood_rings, body_color, cap_start=True, cap_end=True)

    # ================================================================
    # 2. SCULPTED WHEEL WELLS & FLARED FENDER ARCHES
    # ================================================================
    for side in (-1.0, 1.0):
        for wy in (-1.25, 1.25):
            well_segs = 10
            r_well_in = 0.362
            r_arch_out = 0.422
            x_in = side * 0.755
            x_mid = side * 0.822
            x_out = side * 0.855

            arch_rings_dark = []
            arch_rings_flare = []
            for k in range(well_segs + 1):
                ang = math.radians(-10 + 200 * k / well_segs)
                cy = wy + math.cos(ang) * r_well_in
                cz = 0.33 + math.sin(ang) * r_well_in
                oy = wy + math.cos(ang) * r_arch_out
                oz = 0.33 + math.sin(ang) * r_arch_out
                arch_rings_dark.append([
                    (side * 0.58, cy, cz),
                    (x_out, cy, cz),
                    (x_out, oy - math.cos(ang) * 0.030, oz - math.sin(ang) * 0.030),
                    (side * 0.58, oy - math.cos(ang) * 0.030, oz - math.sin(ang) * 0.030),
                ])
                arch_rings_flare.append([
                    (x_mid, cy + math.cos(ang) * 0.012, cz + math.sin(ang) * 0.012),
                    (x_out, cy + math.cos(ang) * 0.012, cz + math.sin(ang) * 0.012),
                    (x_out - side * 0.015, oy, oz),
                    (x_in, oy, oz),
                ])
            d.loft(arch_rings_dark, "GrilleDark", cap_start=True, cap_end=True)
            d.loft(arch_rings_flare, body_color, cap_start=True, cap_end=True)

            # Dark circular wheel-well backdrop disc sitting strictly inside the arch (zero square corner poke-through!)
            s._cyl_x(d, side * 0.815, wy, 0.365, 0.335, 0.020, 14, "GrilleDark")

        # Lower dark rocker panel / side skirt connecting front & rear arches
        d.box((side * 0.780, 0.0, 0.282), (0.085, 1.76, 0.095), "TrimDark")
        # Subtle mid-door protective side molding strip
        d.box((side * 0.818, -0.02, 0.565), (0.024, 1.62, 0.042), "TrimDark")

    # ================================================================
    # 3. GREENHOUSE / CABIN (Recessed Glass + Clean Flush A/B/C Pillars + Roof)
    # ================================================================
    # Slightly sleeker roof height (1.46m + crown -> 1.485m) and raked windshield
    glass_stations = [
        # (y, z_bot, z_top, w_bot, w_top)
        (-1.80, 0.94, 0.99, 0.72, 0.69),
        (-1.38, 0.94, 1.43, 0.74, 0.59),
        (-0.40, 0.93, 1.44, 0.75, 0.60),
        (0.30,  0.92, 1.43, 0.75, 0.60),
        (0.95,  0.91, 0.97, 0.73, 0.70),
    ]
    glass_rings = [
        [(-wb, y, zb), (wb, y, zb), (wt, y, zt), (-wt, y, zt)]
        for (y, zb, zt, wb, wt) in glass_stations
    ]
    s.loft(glass_rings, "GlassDark", cap_start=True, cap_end=True)

    # Crowned body-colored roof cap sitting cleanly over the cabin & pillars
    roof_stations = [
        (-1.46, 1.425, 1.458, 0.605, 0.555, 0.014),
        (-1.32, 1.430, 1.468, 0.625, 0.570, 0.019),
        (-0.40, 1.435, 1.475, 0.635, 0.580, 0.021),
        (0.28,  1.428, 1.466, 0.625, 0.570, 0.018),
        (0.38,  1.412, 1.445, 0.605, 0.550, 0.012),
    ]
    roof_rings = [
        [(-wb, y, zb), (wb, y, zb), (wt, y, zt), (0.0, y, zt + cr), (-wt, y, zt)]
        for (y, zb, zt, wb, wt, cr) in roof_stations
    ]
    d.loft(roof_rings, body_color, cap_start=True, cap_end=True)

    # Clean rear roof lip spoiler (flush with rear roof edge)
    d.box((0.0, -1.49, 1.442), (1.16, 0.13, 0.044), body_color, rot=(9, 0, 0))
    # Subtle short roof antenna at rear center
    d.tapered_box((0.0, -1.22, 1.478), (0.0, -1.36, 1.595), 0.022, 0.022, 0.010, 0.010, "TrimDark")

    # Flush mitered A, B, and C pillars using quad_prism (zero protruding ears!)
    for side in (-1.0, 1.0):
        # A-pillar: bottom sits cleanly on cowl, top tucks cleanly under roof rail
        a_bot = [
            (side * 0.725, 0.99, 0.915),
            (side * 0.768, 0.99, 0.915),
            (side * 0.768, 0.89, 0.915),
            (side * 0.725, 0.89, 0.915),
        ]
        a_top = [
            (side * 0.580, 0.36, 1.435),
            (side * 0.620, 0.36, 1.435),
            (side * 0.620, 0.27, 1.435),
            (side * 0.580, 0.27, 1.435),
        ]
        if side < 0:
            a_bot.reverse()
            a_top.reverse()
        d.quad_prism(a_bot, a_top, body_color)

        # B-pillar: clean dark upright pillar between front & rear side windows
        b_bot = [
            (side * 0.735, -0.22, 0.925),
            (side * 0.770, -0.22, 0.925),
            (side * 0.770, -0.32, 0.925),
            (side * 0.735, -0.32, 0.925),
        ]
        b_top = [
            (side * 0.595, -0.24, 1.438),
            (side * 0.628, -0.24, 1.438),
            (side * 0.628, -0.34, 1.438),
            (side * 0.595, -0.34, 1.438),
        ]
        if side < 0:
            b_bot.reverse()
            b_top.reverse()
        d.quad_prism(b_bot, b_top, "TrimDark")

        # C-pillar: sturdy body-colored hatchback pillar seamlessly matching rear glass slope & roof edge!
        c_bot = [
            (side * 0.715, -1.52, 0.935),
            (side * 0.768, -1.52, 0.935),
            (side * 0.760, -1.81, 0.935),
            (side * 0.710, -1.81, 0.935),
        ]
        c_top = [
            (side * 0.575, -1.24, 1.435),
            (side * 0.620, -1.24, 1.435),
            (side * 0.612, -1.43, 1.435),
            (side * 0.570, -1.43, 1.435),
        ]
        if side < 0:
            c_bot.reverse()
            c_top.reverse()
        d.quad_prism(c_bot, c_top, body_color)

        # Window beltline rubber trim along bottom of side windows
        d.tapered_box(
            (side * 0.768, 0.89, 0.932),
            (side * 0.765, -1.56, 0.952),
            0.030, 0.032, 0.030, 0.032, "TrimDark"
        )

    # ================================================================
    # 4. FRONT END: Bumper, Grille, Headlights, Indicators, License Plate
    # ================================================================
    fb_rings = [
        [(-0.75, 1.66, 0.27), (-0.75, 1.66, 0.49), (-0.805, 1.66, 0.47), (-0.805, 1.66, 0.30)],
        [(-0.73, 1.96, 0.27), (-0.73, 1.96, 0.50), (-0.775, 1.96, 0.48), (-0.775, 1.96, 0.30)],
        [(-0.62, 2.05, 0.28), (-0.62, 2.05, 0.50), (-0.640, 2.075, 0.47), (-0.640, 2.075, 0.31)],
        [(0.62,  2.05, 0.28), (0.62,  2.05, 0.50), (0.640,  2.075, 0.47), (0.640,  2.075, 0.31)],
        [(0.73,  1.96, 0.27), (0.73,  1.96, 0.50), (0.775,  1.96, 0.48), (0.775,  1.96, 0.30)],
        [(0.75,  1.66, 0.27), (0.75,  1.66, 0.49), (0.805,  1.66, 0.47), (0.805,  1.66, 0.30)],
    ]
    d.loft(fb_rings, "TrimDark", cap_start=True, cap_end=True)
    d.box((0.0, 2.015, 0.39), (1.36, 0.12, 0.215), "TrimDark")
    d.box((0.0, 2.050, 0.33), (0.84, 0.06, 0.082), "GrilleDark")

    # Front grille housing + horizontal slats + chrome badge
    d.box((0.0, 1.985, 0.615), (0.84, 0.06, 0.155), "GrilleDark")
    for gz in (0.578, 0.615, 0.652):
        d.box((0.0, 2.014, gz), (0.80, 0.02, 0.017), "TrimDark")
    d.box((0.0, 2.030, 0.598), (0.74, 0.016, 0.020), "Chrome")
    d.box((0.0, 2.040, 0.615), (0.090, 0.024, 0.072), "Chrome")

    # Headlight housings + warm lenses + amber corner indicators + fog lights
    for side in (-1.0, 1.0):
        d.box((side * 0.555, 1.955, 0.625), (0.30, 0.10, 0.148), "TrimDark", rot=(0, 0, side * -10))
        d.box((side * 0.525, 2.000, 0.625), (0.205, 0.055, 0.118), "Headlight", rot=(0, 0, side * -10))
        d.box((side * 0.672, 1.942, 0.625), (0.082, 0.072, 0.118), "Indicator", rot=(0, 0, side * -16))
        d.box((side * 0.535, 2.060, 0.345), (0.125, 0.03, 0.062), "Headlight", rot=(0, 0, side * -8))

    # Front EU-style license plate (blue EU strip on viewer's LEFT when facing the front = +X)
    d.box((0.0, 2.084, 0.43), (0.49, 0.018, 0.122), "GrilleDark")      # frame, back face 2.075
    d.box((-0.03, 2.101, 0.43), (0.40, 0.016, 0.102), "PlateWhite")    # white part, x -0.23..0.17
    d.box((0.20, 2.101, 0.43), (0.06, 0.016, 0.102), "PlateBlue")      # EU strip, x 0.17..0.23, side by side

    # ================================================================
    # 5. REAR END: Bumper, Taillights, Hatch Handle, Plate, Exhaust
    # ================================================================
    d.box((0.0, -1.99, 0.405), (1.44, 0.13, 0.225), "TrimDark")
    for side in (-1.0, 1.0):
        d.box((side * 0.745, -1.84, 0.395), (0.115, 0.36, 0.215), "TrimDark")
    d.box((0.0, -2.035, 0.320), (1.02, 0.05, 0.072), "GrilleDark")

    # Taillight clusters (red brake + amber turn + white reverse)
    for side in (-1.0, 1.0):
        d.box((side * 0.615, -1.955, 0.76), (0.26, 0.09, 0.195), "TrimDark", rot=(0, 0, side * 8))
        d.box((side * 0.610, -1.995, 0.805), (0.22, 0.045, 0.092), "Taillight", rot=(0, 0, side * 8))
        d.box((side * 0.665, -1.995, 0.712), (0.10, 0.045, 0.060), "Indicator", rot=(0, 0, side * 8))
        d.box((side * 0.557, -1.995, 0.712), (0.09, 0.045, 0.060), "ReverseLight", rot=(0, 0, side * 8))
        d.box((side * 0.545, -2.060, 0.415), (0.14, 0.022, 0.036), "Taillight")

    # Rear EU-style license plate (blue EU strip on viewer's LEFT when facing the rear = -X)
    d.box((0.0, -2.000, 0.635), (0.49, 0.030, 0.122), "GrilleDark")    # frame, sunk into tailgate, face -2.015
    d.box((0.03, -2.023, 0.635), (0.40, 0.016, 0.102), "PlateWhite")   # white part, x -0.17..0.23
    d.box((-0.20, -2.023, 0.635), (0.06, 0.016, 0.102), "PlateBlue")   # EU strip, x -0.23..-0.17, side by side
    d.box((0.0, -2.004, 0.735), (0.50, 0.036, 0.030), "TrimDark")
    d.box((0.0, -1.992, 0.845), (0.085, 0.040, 0.070), "Chrome")
    # Cute rear wiper blade
    d.tapered_box((0.0, -1.80, 0.99), (0.24, -1.78, 1.07), 0.022, 0.022, 0.016, 0.016, "TrimDark")

    # Chrome exhaust tip on rear right
    d.tapered_box((0.46, -1.92, 0.275), (0.46, -2.075, 0.275), 0.062, 0.058, 0.064, 0.060, "Chrome")
    d.tapered_box((0.46, -2.065, 0.275), (0.46, -2.082, 0.275), 0.044, 0.042, 0.044, 0.042, "GrilleDark")

    # ================================================================
    # 6. SIDE DETAILS: Mirrors, Door Handles, Front Wipers
    # ================================================================
    for side in (-1.0, 1.0):
        d.tapered_box(
            (side * 0.765, 0.64, 0.935),
            (side * 0.865, 0.61, 0.975),
            0.034, 0.040, 0.028, 0.034, "TrimDark"
        )
        d.box((side * 0.895, 0.615, 0.985), (0.112, 0.086, 0.090), body_color, rot=(0, 0, side * -12))
        d.box((side * 0.900, 0.573, 0.985), (0.092, 0.018, 0.070), "GlassDark", rot=(0, 0, side * -12))

        d.box((side * 0.818, -0.05, 0.84), (0.038, 0.13, 0.032), "TrimDark")
        d.box((side * 0.818, -0.82, 0.85), (0.038, 0.13, 0.032), "TrimDark")

    d.tapered_box((-0.12, 0.95, 0.952), (-0.58, 0.87, 1.030), 0.022, 0.018, 0.016, 0.014, "TrimDark")
    d.tapered_box((0.42, 0.95, 0.952), (-0.02, 0.88, 1.022), 0.022, 0.018, 0.016, 0.014, "TrimDark")

    # ================================================================
    # 7. FOUR DETAILED LOW-POLY WHEELS (resting flush on Z = 0.000)
    # ================================================================
    for side in (-1.0, 1.0):
        for wy in (-1.25, 1.25):
            s.wheel(side * 0.742, wy, 0.330, side, s, d)

    return s, d


def build_blender_objects(name, solid, deco, apply_unity_turn=True):
    """Creates the two Blender mesh objects (<name> and <name>_Deco) with clean normals and UVs."""
    objs = []
    turn = Matrix.Rotation(math.pi, 4, "Z") if apply_unity_turn else Matrix.Identity(4)

    for shape, suffix in ((solid, ""), (deco, "_Deco")):
        if not shape or not shape.f:
            continue
        used = list(dict.fromkeys(shape.c))
        me = bpy.data.meshes.new(name + suffix)
        me.from_pydata([turn @ v for v in shape.v], [], shape.f)
        for cname in used:
            me.materials.append(get_mat(cname))
        for poly, cname in zip(me.polygons, shape.c):
            poly.material_index = used.index(cname)

        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        bm.to_mesh(me)
        bm.free()

        uv_layer = me.uv_layers.new(name="UVMap").data
        for p in me.polygons:
            n = p.normal
            for li, vi in zip(p.loop_indices, p.vertices):
                co = me.vertices[vi].co
                q = (-co.x, -co.y, co.z)
                uv_layer[li].uv = (q[0], q[1]) if abs(n.z) > 0.6 else (q[0], q[2]) if abs(n.y) > abs(n.x) else (q[1], q[2])

        for p in me.polygons:
            p.use_smooth = False

        obj = bpy.data.objects.new(name + suffix, me)
        bpy.context.collection.objects.link(obj)
        objs.append(obj)

    return objs


def export_cars(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    for name, color in (("CarBlue", "Car"), ("CarRed", "Red"), ("CarWhite", "White")):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        MATS.clear()
        s, d = build_car(color)
        objs = build_blender_objects(name, s, d, apply_unity_turn=True)

        all_pts = [o.matrix_world @ Vector(b) for o in objs for b in o.bound_box]
        xs = [p.x for p in all_pts]
        ys = [p.y for p in all_pts]
        zs = [p.z for p in all_pts]
        tris = sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)

        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        fbx_path = os.path.join(out_dir, name + ".fbx")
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
            f"EXPORTED {name}: {tris} tris | "
            f"X=[{min(xs):.3f},{max(xs):.3f}] ({max(xs)-min(xs):.3f}m) "
            f"Y=[{min(ys):.3f},{max(ys):.3f}] ({max(ys)-min(ys):.3f}m) "
            f"Z=[{min(zs):.3f},{max(zs):.3f}] ({max(zs)-min(zs):.3f}m)"
        )


def render_preview(png_path):
    """Renders a bright showcase with Front 3/4 (Blue), Rear 3/4 (White), and Side Profile (Red) all clearly in frame."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    scene = bpy.context.scene

    placements = [
        ("CarWhite", "White", (-2.2,  0.2, 0.0), -42),   # Rear 3/4 clearly showing taillights, plate, exhaust
        ("CarBlue",  "Car",   (2.2,   0.0, 0.0), 142),   # Front 3/4 clearly showing grille, headlights, hood
        ("CarRed",   "Red",   (0.0,   4.0, 0.0), -90),   # Pure side profile showing silhouette & wheels
    ]
    for name, color, loc, yaw_deg in placements:
        s, d = build_car(color)
        objs = build_blender_objects(name, s, d, apply_unity_turn=False)
        for o in objs:
            o.location = Vector(loc)
            o.rotation_euler = (0.0, 0.0, math.radians(yaw_deg))

    bpy.ops.mesh.primitive_plane_add(size=50.0, location=(0.0, 0.0, 0.0))
    ground = bpy.context.active_object
    gm = bpy.data.materials.new("Ground")
    if gm.node_tree:
        bsdf = next((n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (0.28, 0.50, 0.14, 1.0)
            bsdf.inputs["Roughness"].default_value = 0.92
    ground.data.materials.append(gm)

    world = bpy.data.worlds.new("Sky")
    scene.world = world
    if world.node_tree:
        bg = world.node_tree.nodes.get("Background")
        if bg:
            bg.inputs["Color"].default_value = (0.45, 0.72, 0.96, 1.0)
            bg.inputs["Strength"].default_value = 0.95

    sun_data = bpy.data.lights.new("Sun", type="SUN")
    sun_data.energy = 3.6
    sun_data.color = (1.0, 0.96, 0.88)
    sun = bpy.data.objects.new("Sun", sun_data)
    bpy.context.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(46), math.radians(15), math.radians(-35))

    fill_data = bpy.data.lights.new("Fill", type="SUN")
    fill_data.energy = 1.1
    fill_data.color = (0.75, 0.88, 1.0)
    fill = bpy.data.objects.new("Fill", fill_data)
    bpy.context.collection.objects.link(fill)
    fill.rotation_euler = (math.radians(60), 0.0, math.radians(140))

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 38.0
    cam = bpy.data.objects.new("Cam", cam_data)
    bpy.context.collection.objects.link(cam)
    cam.location = Vector((0.0, -8.8, 3.2))
    direction = Vector((0.0, 1.2, 0.65)) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam

    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            scene.render.engine = eng
            break
        except Exception:
            pass
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 900
    scene.render.resolution_percentage = 100
    scene.render.filepath = png_path
    scene.render.image_settings.file_format = "PNG"
    bpy.ops.render.render(write_still=True)
    print(f"PREVIEW SAVED: {png_path}")


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not argv:
        print("Usage: blender -b --factory-startup -P make_cars.py -- <out_dir> [--preview <png_path>]")
        sys.exit(1)
    out_dir = os.path.abspath(argv[0])
    export_cars(out_dir)
    if "--preview" in argv:
        p_idx = argv.index("--preview") + 1
        render_preview(os.path.abspath(argv[p_idx]))
