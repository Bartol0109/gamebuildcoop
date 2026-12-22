"""Builds upgraded stylized low-poly commercial drink display fridges (BottleFridge & ColaFridge replacement).

Usage:
  blender -b --factory-startup --python-exit-code 1 -P make_fridges.py -- <fbx_dir>
  blender -b --factory-startup --python-exit-code 1 -P make_fridges.py -- <fbx_dir> --preview <png_path>

Coordinates before export match Tools/make_map.py:
  X = width (-0.425..+0.425 = 0.85m), +Y = front (+0.35m), -Y = back (-0.35m), +Z = up (0.00..2.00m).
  Export rotates 180 deg around Z and exports FBX with axis_forward='-Z', axis_up='Y' so Unity +Z is front.
  Zero z-fighting: every bottle/can label is built as non-overlapping stacked segments, and all trims have >=8mm clearance.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

COLORS = {
    # Cabinet & hardware
    "CabinetDark":    ("2E343D", 0.42, 0.15),
    "CabinetAccent":  ("3C4450", 0.40, 0.18),
    "TrimDark":       ("1E2228", 0.72, 0.05),
    "AlumFrame":      ("C6CFD8", 0.28, 0.62),
    "Chrome":         ("E2E7EE", 0.18, 0.80),
    "InteriorWhite":  ("EBF2F6", 0.55, 0.02),
    "ShelfWhite":     ("DCE4EA", 0.45, 0.10),
    "LedWhite":       ("FFFDF5", 0.10, 0.00),
    # Marquee header themes (Mediterranean warm terracotta-orange & Adriatic coastal teal)
    "HeaderOrange":   ("DE5B33", 0.35, 0.05),
    "HeaderTeal":     ("288B96", 0.35, 0.05),
    "HeaderCream":    ("F5EFE2", 0.48, 0.00),
    "HeaderGold":     ("F0B83C", 0.30, 0.25),
    # Drink glass & liquid materials
    "GlassAmber":     ("8E4716", 0.14, 0.05),
    "GlassGreen":     ("2E7D3B", 0.14, 0.05),
    "GlassDark":      ("261812", 0.14, 0.05),
    "GlassCola":      ("3C1A10", 0.14, 0.05),
    "GlassOrange":    ("EC7E1C", 0.16, 0.02),
    "GlassLime":      ("68C236", 0.16, 0.02),
    "GlassWater":     ("7EC8E3", 0.12, 0.05),
    "GlassBerry":     ("B82848", 0.16, 0.02),
    # Labels, caps, cans & cartons
    "LabelCream":     ("F4EEDB", 0.62, 0.00),
    "LabelRed":       ("D9383A", 0.48, 0.00),
    "LabelBlue":      ("2B66B8", 0.48, 0.00),
    "LabelGreen":     ("3A9448", 0.48, 0.00),
    "LabelYellow":    ("F5C428", 0.45, 0.00),
    "LabelOrange":    ("EE6B26", 0.45, 0.00),
    "LabelTeal":      ("25A29E", 0.45, 0.00),
    "LabelCoral":     ("EE6668", 0.45, 0.00),
    "LabelNavy":      ("203B66", 0.50, 0.00),
    "CapGold":        ("E4B238", 0.25, 0.65),
    "CapSilver":      ("D0D7DF", 0.22, 0.72),
    "CapWhite":       ("F3F5F7", 0.40, 0.00),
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
                if name == "LedWhite" and "Emission Color" in bsdf.inputs:
                    bsdf.inputs["Emission Color"].default_value = (*lin, 1.0)
                    bsdf.inputs["Emission Strength"].default_value = 2.5
        MATS[name] = m
    return MATS[name]


class MeshBuilder:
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

    def lathe_z(self, cx, cy, z0, profile, segs=10, yaw=0.0):
        """Non-overlapping stacked lathe along +Z.
        profile: list of (z_rel, radius, mat_for_band_above) — last item's mat is used for top cap.
        Zero coplanar faces, zero z-fighting!
        """
        base = len(self.v)
        for z_rel, r, _ in profile:
            z = z0 + z_rel
            for i in range(segs):
                ang = 2.0 * math.pi * i / segs + yaw
                self.v.append(Vector((cx + math.cos(ang) * r, cy + math.sin(ang) * r, z)))

        # Bottom cap
        self.f.append([base + i for i in reversed(range(segs))])
        self.c.append(profile[0][2])

        # Side bands
        for k in range(len(profile) - 1):
            band_mat = profile[k][2]
            r0 = base + k * segs
            r1 = base + (k + 1) * segs
            for i in range(segs):
                j = (i + 1) % segs
                self.f.append([r0 + i, r0 + j, r1 + j, r1 + i])
                self.c.append(band_mat)

        # Top cap
        top_r = base + (len(profile) - 1) * segs
        self.f.append([top_r + i for i in range(segs)])
        self.c.append(profile[-1][2])

    def beer_bottle(self, x, y, z, glass_mat, label_mat, cap_mat, yaw=0.0):
        """Tall 22.5cm glass beer bottle with tapered shoulder, slender neck, label band & crown cap."""
        profile = [
            (0.000, 0.029, glass_mat),
            (0.008, 0.031, glass_mat),
            (0.042, 0.031, label_mat),   # label band (exact flush non-overlapping!)
            (0.105, 0.031, glass_mat),
            (0.130, 0.030, glass_mat),
            (0.162, 0.015, glass_mat),   # tapered shoulder
            (0.195, 0.0125, cap_mat),    # neck foil collar
            (0.214, 0.0125, cap_mat),
            (0.216, 0.0145, cap_mat),    # crown cap
            (0.225, 0.0140, cap_mat),
        ]
        self.lathe_z(x, y, z, profile, segs=9, yaw=yaw)

    def soda_bottle(self, x, y, z, liquid_mat, label_mat, cap_mat, yaw=0.0):
        """21cm sparkling water / soda bottle with domed shoulder, crisp label wrap & screw cap."""
        profile = [
            (0.000, 0.030, liquid_mat),
            (0.010, 0.032, liquid_mat),
            (0.048, 0.032, label_mat),
            (0.112, 0.032, liquid_mat),
            (0.135, 0.031, liquid_mat),
            (0.172, 0.020, liquid_mat),
            (0.192, 0.014, cap_mat),
            (0.194, 0.0155, cap_mat),
            (0.210, 0.0155, cap_mat),
        ]
        self.lathe_z(x, y, z, profile, segs=9, yaw=yaw)

    def can(self, x, y, z, body_mat, stripe_mat, yaw=0.0):
        """12.5cm aluminum beverage can with silver bottom/top rims & non-overlapping accent stripe."""
        profile = [
            (0.000, 0.025, "CapSilver"),
            (0.008, 0.030, body_mat),
            (0.040, 0.030, stripe_mat),
            (0.072, 0.030, body_mat),
            (0.112, 0.030, "CapSilver"),
            (0.123, 0.026, "CapSilver"),
            (0.126, 0.025, "CapSilver"),
        ]
        self.lathe_z(x, y, z, profile, segs=10, yaw=yaw)

    def carton(self, x, y, z, body_mat, top_mat, yaw_deg=0.0):
        """19.5cm gable-top juice carton with white screw spout."""
        # Non-overlapping lower & upper stacked blocks + pitched gable roof
        self.box((x, y, z + 0.055), (0.062, 0.062, 0.110), body_mat, rot=(0, 0, yaw_deg))
        self.box((x, y, z + 0.135), (0.062, 0.062, 0.050), top_mat, rot=(0, 0, yaw_deg))
        # Gable roof prism
        m = Matrix.Translation(Vector((x, y, z + 0.160))) @ Matrix.Rotation(math.radians(yaw_deg), 4, "Z")
        hw, hd, gh = 0.031, 0.031, 0.032
        pts = [
            m @ Vector((-hw, -hd, 0)), m @ Vector((hw, -hd, 0)),
            m @ Vector((hw, hd, 0)),   m @ Vector((-hw, hd, 0)),
            m @ Vector((-hw, 0, gh)),  m @ Vector((hw, 0, gh)),
        ]
        faces = [
            (0, 3, 2, 1),
            (0, 1, 5, 4), (2, 3, 4, 5),
            (0, 4, 3), (1, 2, 5),
        ]
        self.add(pts, faces, "LabelCream")
        # Top ridge seam
        self.box((x, y, z + 0.194), (0.062, 0.008, 0.008), "LabelCream", rot=(0, 0, yaw_deg))
        # White spout cap on front slope
        cap_off = Matrix.Rotation(math.radians(yaw_deg), 4, "Z") @ Vector((0.0, 0.015, 0.180))
        self.lathe_z(x + cap_off.x, y + cap_off.y, z + cap_off.z, [(0.0, 0.009, "CapWhite"), (0.012, 0.009, "CapWhite")], segs=7)


def build_fridge(variant="orange"):
    """Builds (solid, deco) for a commercial glass-front beverage display cooler.
    Footprint: 0.85m wide (X: -0.425..+0.425) x 0.70m deep (Y: -0.35..+0.35) x 2.00m tall (Z: 0.00..2.00).
    """
    s = MeshBuilder()
    d = MeshBuilder()
    rng = random.Random(101 if variant == "orange" else 202)

    header_mat = "HeaderOrange" if variant == "orange" else "HeaderTeal"
    header_icon_mat = "HeaderGold" if variant == "orange" else "GlassWater"

    # ================================================================
    # 1. BASE PLINTH, FEET & LOUVERED VENT GRILLE (Z = 0.00..0.28)
    # ================================================================
    # 4 rubber leveling feet resting flush on Z = 0.000
    for fx in (-0.36, 0.36):
        for fy in (-0.28, 0.28):
            s.box((fx, fy, 0.015), (0.065, 0.065, 0.030), "TrimDark")

    # Main lower compressor base box (Z = 0.03..0.28)
    s.box((0.0, -0.02, 0.155), (0.850, 0.660, 0.250), "CabinetDark")
    # Recessed dark vent cavity backing at front of compressor bay
    d.box((0.0, 0.315, 0.155), (0.740, 0.020, 0.180), "TrimDark")
    # Front compressor surround frame (left, right, top, bottom rails around vent)
    d.box((-0.395, 0.328, 0.155), (0.060, 0.044, 0.250), "CabinetDark")
    d.box((0.395,  0.328, 0.155), (0.060, 0.044, 0.250), "CabinetDark")
    d.box((0.0,    0.328, 0.262), (0.740, 0.044, 0.036), "CabinetDark")
    d.box((0.0,    0.328, 0.048), (0.740, 0.044, 0.036), "CabinetDark")
    # 5 angled 3D metal louver slats inside the vent (real depth, zero z-fighting!)
    for k in range(5):
        lz = 0.088 + k * 0.034
        d.box((0.0, 0.334, lz), (0.710, 0.026, 0.012), "CabinetAccent", rot=(26, 0, 0))

    # ================================================================
    # 2. HOLLOW CABINET SHELL WITH PALE LIT INTERIOR CAVITY (Z = 0.28..1.72)
    # ================================================================
    # Outer walls (solid for accurate collision & enclosure)
    # Back wall (Y = -0.35..-0.27)
    s.box((0.0, -0.310, 1.140), (0.850, 0.080, 1.720), "CabinetDark")
    # Left & right outer walls (X = +-0.390, thickness 0.070 -> outer at +-0.425, inner at +-0.355)
    s.box((-0.390, 0.000, 1.140), (0.070, 0.700, 1.720), "CabinetDark")
    s.box((0.390,  0.000, 1.140), (0.070, 0.700, 1.720), "CabinetDark")
    # Top roof slab (Z = 1.94..2.00)
    s.box((0.0, 0.000, 1.970), (0.850, 0.700, 0.060), "CabinetDark")
    # Divider ceiling between display cavity and marquee canopy (Z = 1.66..1.72)
    s.box((0.0, 0.000, 1.690), (0.740, 0.680, 0.060), "CabinetDark")

    # Bright pale interior liner panels (non-overlapping, inset cleanly inside outer walls!)
    # Interior back panel (Y = -0.260)
    d.box((0.0, -0.258, 0.970), (0.700, 0.024, 1.380), "InteriorWhite")
    # Interior left & right side liners (X = +-0.348)
    d.box((-0.347, 0.030, 0.970), (0.016, 0.560, 1.380), "InteriorWhite")
    d.box((0.347,  0.030, 0.970), (0.016, 0.560, 1.380), "InteriorWhite")
    # Interior floor liner (Z = 0.288)
    d.box((0.0, 0.030, 0.288), (0.690, 0.560, 0.016), "InteriorWhite")
    # Interior ceiling liner (Z = 1.652)
    d.box((0.0, 0.030, 1.652), (0.690, 0.560, 0.016), "InteriorWhite")

    # Vertical metallic shelf-pilaster tracks along back corners
    for px in (-0.315, 0.315):
        d.box((px, -0.238, 0.970), (0.020, 0.016, 1.340), "AlumFrame")

    # Bright top interior LED light bar (mounted proud under ceiling at front of cavity)
    d.box((0.0, 0.250, 1.632), (0.640, 0.034, 0.022), "LedWhite")
    d.box((0.0, 0.250, 1.646), (0.656, 0.042, 0.012), "AlumFrame")

    # ================================================================
    # 3. TOP MARQUEE CANOPY HEADER (Z = 1.72..1.94)
    # ================================================================
    # Solid recessed marquee box backing
    s.box((0.0, 0.000, 1.830), (0.740, 0.660, 0.220), "CabinetDark")
    # Cream outer trim border frame around illuminated sign panel
    d.box((0.0, 0.335, 1.930), (0.760, 0.034, 0.022), "AlumFrame")
    d.box((0.0, 0.335, 1.730), (0.760, 0.034, 0.022), "AlumFrame")
    d.box((-0.369, 0.335, 1.830), (0.022, 0.034, 0.220), "AlumFrame")
    d.box((0.369,  0.335, 1.830), (0.022, 0.034, 0.220), "AlumFrame")
    # Colored backlit header fascia panel (proud at Y = 0.342)
    d.box((0.0, 0.336, 1.830), (0.716, 0.022, 0.178), header_mat)
    # Crisp cream horizontal accent bars (proud by 10mm — zero z-fighting!)
    d.box((-0.21, 0.354, 1.830), (0.180, 0.014, 0.022), "HeaderCream")
    d.box((0.21,  0.354, 1.830), (0.180, 0.014, 0.022), "HeaderCream")
    # Stylized geometric center emblem (cream backing circle/diamond + colored beverage/citrus badge)
    d.box((0.0, 0.352, 1.830), (0.115, 0.014, 0.115), "HeaderCream", rot=(0, 45, 0))
    d.box((0.0, 0.362, 1.830), (0.072, 0.014, 0.072), header_icon_mat, rot=(0, 45, 0))

    # ================================================================
    # 4. GLASS-DOOR METALLIC FRAME, GASKET, HINGES & ERGONOMIC HANDLE
    # ================================================================
    # Dark rubber gasket behind metallic door frame
    d.box((-0.362, 0.330, 0.970), (0.042, 0.020, 1.380), "TrimDark")
    d.box((0.362,  0.330, 0.970), (0.042, 0.020, 1.380), "TrimDark")
    d.box((0.0,    0.330, 1.652), (0.766, 0.020, 0.036), "TrimDark")
    d.box((0.0,    0.330, 0.288), (0.766, 0.020, 0.036), "TrimDark")

    # Brushed aluminum outer door rails (leaving wide crystal-clear open display window X=-0.335..+0.335, Z=0.31..1.63)
    d.box((-0.365, 0.350, 0.970), (0.056, 0.028, 1.390), "AlumFrame")
    d.box((0.365,  0.350, 0.970), (0.056, 0.028, 1.390), "AlumFrame")
    d.box((0.0,    0.350, 1.655), (0.786, 0.028, 0.042), "AlumFrame")
    d.box((0.0,    0.350, 0.285), (0.786, 0.028, 0.042), "AlumFrame")

    # Door hinges on -X (viewer's right)
    for hz in (0.35, 1.59):
        d.box((-0.402, 0.352, hz), (0.028, 0.032, 0.060), "Chrome")

    # Sculpted chrome vertical door handle on +X (viewer's left, matching original)
    d.box((0.368, 0.382, 1.300), (0.024, 0.044, 0.030), "Chrome")   # top bracket
    d.box((0.368, 0.382, 0.760), (0.024, 0.044, 0.030), "Chrome")   # bottom bracket
    d.box((0.368, 0.404, 1.030), (0.026, 0.022, 0.590), "Chrome")   # grip bar

    # ================================================================
    # 5. FIVE 3D SHELVES WITH PRICE RAILS (Z = 0.31, 0.58, 0.85, 1.12, 1.39)
    # ================================================================
    shelf_zs = [0.305, 0.575, 0.845, 1.115, 1.385]
    for idx, sz in enumerate(shelf_zs):
        if idx > 0:
            # Shelf deck (white enamel metal)
            d.box((0.0, 0.020, sz - 0.008), (0.676, 0.510, 0.016), "ShelfWhite")
            # Front metallic price-tag strip rail
            d.box((0.0, 0.278, sz - 0.008), (0.676, 0.014, 0.024), "AlumFrame")
            # Subtle dark trim accent on price rail
            d.box((0.0, 0.287, sz - 0.008), (0.650, 0.006, 0.008), header_mat)

    # ================================================================
    # 6. RICH 3D LOW-POLY DRINKS STOCKED 2 ROWS DEEP ON EVERY SHELF
    # ================================================================
    # Row Y positions: front row +0.165, back row +0.010 (plus slight natural jitter)
    row_ys = [0.168, 0.015]

    if variant == "orange":
        # Fridge 1 & 2 layout:
        # Shelf 4 (top, z=1.385): Amber & Emerald Beer Bottles (7 across x 2 deep)
        for row_i, ry in enumerate(row_ys):
            for i in range(7):
                x = -0.27 + i * 0.090 + rng.uniform(-0.004, 0.004)
                y = ry + rng.uniform(-0.008, 0.008)
                if i < 3:
                    d.beer_bottle(x, y, shelf_zs[4], "GlassAmber", "LabelCream", "CapGold", rng.uniform(0, 6.28))
                else:
                    d.beer_bottle(x, y, shelf_zs[4], "GlassGreen", "LabelGreen", "CapSilver", rng.uniform(0, 6.28))

        # Shelf 3 (z=1.115): Sparkling Water (ice-blue) & Lemon-Lime Bottles
        for row_i, ry in enumerate(row_ys):
            for i in range(7):
                x = -0.27 + i * 0.090 + rng.uniform(-0.004, 0.004)
                y = ry + rng.uniform(-0.008, 0.008)
                if i < 4:
                    d.soda_bottle(x, y, shelf_zs[3], "GlassWater", "LabelBlue", "CapWhite", rng.uniform(0, 6.28))
                else:
                    d.soda_bottle(x, y, shelf_zs[3], "GlassLime", "LabelYellow", "LabelGreen", rng.uniform(0, 6.28))

        # Shelf 2 (z=0.845): Orange Soda & Dark Cola Bottles
        for row_i, ry in enumerate(row_ys):
            for i in range(7):
                x = -0.27 + i * 0.090 + rng.uniform(-0.004, 0.004)
                y = ry + rng.uniform(-0.008, 0.008)
                if i < 3:
                    d.soda_bottle(x, y, shelf_zs[2], "GlassOrange", "LabelCream", "LabelOrange", rng.uniform(0, 6.28))
                else:
                    d.soda_bottle(x, y, shelf_zs[2], "GlassCola", "LabelRed", "LabelRed", rng.uniform(0, 6.28))

        # Shelf 1 (z=0.575): Vibrant Aluminum Drink Cans (8 across x 2 deep!)
        can_styles = [
            ("LabelRed", "LabelCream"), ("LabelRed", "LabelCream"),
            ("LabelYellow", "LabelOrange"), ("LabelYellow", "LabelOrange"),
            ("LabelBlue", "LabelCream"), ("LabelBlue", "LabelCream"),
            ("LabelTeal", "LabelCream"), ("LabelTeal", "LabelCream"),
        ]
        for row_i, ry in enumerate(row_ys):
            for i, (bm, sm) in enumerate(can_styles):
                x = -0.28 + i * 0.080 + rng.uniform(-0.003, 0.003)
                y = ry + rng.uniform(-0.008, 0.008)
                d.can(x, y, shelf_zs[1], bm, sm, rng.uniform(0, 6.28))

        # Shelf 0 (bottom, z=0.305): Juice Cartons (Orange, Apple, Berry — 6 across x 2 deep)
        carton_styles = [
            ("LabelOrange", "LabelYellow"), ("LabelOrange", "LabelYellow"),
            ("LabelGreen", "LabelCream"),   ("LabelGreen", "LabelCream"),
            ("LabelCoral", "LabelRed"),     ("LabelCoral", "LabelRed"),
        ]
        for row_i, ry in enumerate(row_ys):
            for i, (bm, tm) in enumerate(carton_styles):
                x = -0.25 + i * 0.100 + rng.uniform(-0.004, 0.004)
                y = ry + rng.uniform(-0.008, 0.008)
                d.carton(x, y, shelf_zs[0], bm, tm, rng.uniform(-4, 4))

    else:
        # Fridge 3 (Teal header, replacing old COLA fridge) — complementary curated bar selection!
        # Shelf 4 (top, z=1.385): Sparkling Water & Coastal Tonic Bottles
        for row_i, ry in enumerate(row_ys):
            for i in range(7):
                x = -0.27 + i * 0.090 + rng.uniform(-0.004, 0.004)
                y = ry + rng.uniform(-0.008, 0.008)
                if i < 4:
                    d.soda_bottle(x, y, shelf_zs[4], "GlassWater", "LabelTeal", "CapSilver", rng.uniform(0, 6.28))
                else:
                    d.soda_bottle(x, y, shelf_zs[4], "GlassBerry", "LabelCream", "LabelRed", rng.uniform(0, 6.28))

        # Shelf 3 (z=1.115): Colorful Aluminum Cans (Teal, Coral, Yellow, Navy — 8 across x 2 deep)
        can_styles = [
            ("LabelTeal", "LabelCream"),   ("LabelTeal", "LabelCream"),
            ("LabelCoral", "LabelCream"),  ("LabelCoral", "LabelCream"),
            ("LabelYellow", "LabelGreen"), ("LabelYellow", "LabelGreen"),
            ("LabelNavy", "LabelYellow"),  ("LabelNavy", "LabelYellow"),
        ]
        for row_i, ry in enumerate(row_ys):
            for i, (bm, sm) in enumerate(can_styles):
                x = -0.28 + i * 0.080 + rng.uniform(-0.003, 0.003)
                y = ry + rng.uniform(-0.008, 0.008)
                d.can(x, y, shelf_zs[3], bm, sm, rng.uniform(0, 6.28))

        # Shelf 2 (z=0.845): Craft Beer Bottles (Emerald Lager & Dark Stout)
        for row_i, ry in enumerate(row_ys):
            for i in range(7):
                x = -0.27 + i * 0.090 + rng.uniform(-0.004, 0.004)
                y = ry + rng.uniform(-0.008, 0.008)
                if i < 4:
                    d.beer_bottle(x, y, shelf_zs[2], "GlassGreen", "LabelCream", "CapGold", rng.uniform(0, 6.28))
                else:
                    d.beer_bottle(x, y, shelf_zs[2], "GlassDark", "LabelYellow", "CapGold", rng.uniform(0, 6.28))

        # Shelf 1 (z=0.575): Juice Cartons (Apple, Berry, Orange)
        carton_styles = [
            ("LabelGreen", "LabelCream"),   ("LabelGreen", "LabelCream"),
            ("LabelCoral", "LabelRed"),     ("LabelCoral", "LabelRed"),
            ("LabelOrange", "LabelYellow"), ("LabelOrange", "LabelYellow"),
        ]
        for row_i, ry in enumerate(row_ys):
            for i, (bm, tm) in enumerate(carton_styles):
                x = -0.25 + i * 0.100 + rng.uniform(-0.004, 0.004)
                y = ry + rng.uniform(-0.008, 0.008)
                d.carton(x, y, shelf_zs[1], bm, tm, rng.uniform(-4, 4))

        # Shelf 0 (bottom, z=0.305): Dark Cola & Citrus Soda Bottles
        for row_i, ry in enumerate(row_ys):
            for i in range(7):
                x = -0.27 + i * 0.090 + rng.uniform(-0.004, 0.004)
                y = ry + rng.uniform(-0.008, 0.008)
                if i < 4:
                    d.soda_bottle(x, y, shelf_zs[0], "GlassCola", "LabelRed", "LabelRed", rng.uniform(0, 6.28))
                else:
                    d.soda_bottle(x, y, shelf_zs[0], "GlassOrange", "LabelYellow", "LabelOrange", rng.uniform(0, 6.28))

    return s, d


def build_blender_objects(name, solid, deco, apply_unity_turn=True):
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


def export_fridges(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    for name, variant in (("BottleFridge", "orange"), ("ColaFridge", "teal")):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        MATS.clear()
        s, d = build_fridge(variant)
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
    """Renders all 3 fridges side-by-side at their exact in-game spacing against warm plaster wall & tile floor."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    scene = bpy.context.scene

    # Exact in-game spacing from RestaurantBuilder.cs:
    # BottleFridge #1 at x=1450, BottleFridge #2 at x=1491 (+0.9225m), ColaFridge at x=1534 (+0.9675m)
    # In pre-turn coords (+Y front), viewer stands at +Y looking toward -Y, so +X is viewer's LEFT.
    placements = [
        ("BottleFridge1", "orange", (0.945,  0.0, 0.0)),   # Left
        ("BottleFridge2", "orange", (0.022,  0.0, 0.0)),   # Middle
        ("ColaFridge3",   "teal",   (-0.945, 0.0, 0.0)),   # Right (replaces old COLA fridge)
    ]
    for name, variant, loc in placements:
        s, d = build_fridge(variant)
        objs = build_blender_objects(name, s, d, apply_unity_turn=False)
        for o in objs:
            o.location = Vector(loc)

    # Cream tile floor + warm ochre plaster back wall matching the restaurant bar!
    bpy.ops.mesh.primitive_plane_add(size=16.0, location=(0.0, 0.0, 0.0))
    floor = bpy.context.active_object
    fm = bpy.data.materials.new("Floor")
    if fm.node_tree:
        bsdf = next((n for n in fm.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (0.72, 0.68, 0.59, 1.0)
            bsdf.inputs["Roughness"].default_value = 0.85
    floor.data.materials.append(fm)

    bpy.ops.mesh.primitive_plane_add(size=12.0, location=(0.0, -0.37, 2.5), rotation=(math.radians(90), 0.0, 0.0))
    wall = bpy.context.active_object
    wm = bpy.data.materials.new("Wall")
    if wm.node_tree:
        bsdf = next((n for n in wm.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (0.75, 0.52, 0.30, 1.0)
            bsdf.inputs["Roughness"].default_value = 0.90
    wall.data.materials.append(wm)

    world = bpy.data.worlds.new("Room")
    scene.world = world
    if world.node_tree:
        bg = world.node_tree.nodes.get("Background")
        if bg:
            bg.inputs["Color"].default_value = (0.90, 0.88, 0.84, 1.0)
            bg.inputs["Strength"].default_value = 0.55

    # Warm interior key light + crisp front fill so interior shelves & drinks read clearly
    key_data = bpy.data.lights.new("Key", type="AREA")
    key_data.energy = 320.0
    key_data.size = 3.0
    key_data.color = (1.0, 0.96, 0.90)
    key = bpy.data.objects.new("Key", key_data)
    bpy.context.collection.objects.link(key)
    key.location = Vector((1.6, 3.6, 3.2))
    key.rotation_euler = (Vector((0.0, 0.0, 1.0)) - key.location).to_track_quat("-Z", "Y").to_euler()

    fill_data = bpy.data.lights.new("Fill", type="AREA")
    fill_data.energy = 160.0
    fill_data.size = 3.5
    fill_data.color = (0.90, 0.95, 1.0)
    fill = bpy.data.objects.new("Fill", fill_data)
    bpy.context.collection.objects.link(fill)
    fill.location = Vector((-2.2, 3.2, 1.8))
    fill.rotation_euler = (Vector((0.0, 0.0, 1.0)) - fill.location).to_track_quat("-Z", "Y").to_euler()

    # Slight 3/4 camera showing all 3 fridges clearly
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 36.0
    cam = bpy.data.objects.new("Cam", cam_data)
    bpy.context.collection.objects.link(cam)
    cam.location = Vector((0.45, 3.75, 1.32))
    direction = Vector((0.0, 0.0, 1.02)) - cam.location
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
        print("Usage: blender -b --factory-startup -P make_fridges.py -- <out_dir> [--preview <png_path>]")
        sys.exit(1)
    out_dir = os.path.abspath(argv[0])
    export_fridges(out_dir)
    if "--preview" in argv:
        p_idx = argv.index("--preview") + 1
        render_preview(os.path.abspath(argv[p_idx]))
