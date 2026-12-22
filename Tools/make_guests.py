"""Guests that can bend: the same fish people as make_characters.py, with jointed limbs, eyelids, pupils and a jaw.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_guests.py -- <fbx_dir> <unused_dir>
Every part is its own object with its origin on the joint. Numbers in a part's name are its measures:
ArmR_<upper>_<fore> and LegR_<thigh>_<shin> in millimetres, LidR_<open>_<tilt> in degrees. BrowR and BrowL turn around the middle of the eye.
Unity (Editor/GuestBuilder.cs) joins the parts into one skinned mesh, so elbows, knees and waist bend smoothly.
"""
import os

_src = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_characters.py")
with open(_src, encoding="utf-8") as fh:
    _text = fh.read()
exec(compile(_text.split("\nCAST = [")[0], _src, "exec"))

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from surfaces import dress  # noqa: E402

ANKLE = .065


class Guest(Fish):
    def build(self):
        self.colors["Mouth"] = "4A1620"
        self.colors["Vest"], self.colors["VestDark"] = "1F6E73", "17474D"
        self.colors.update(
            Navy="1F3452", Cream="F7F3E8", Coral="E85D4A", Mint="52C4A0",
            Yellow="F7C948", Teal="2BB3A3", Denim="3B5E8C", Burgundy="7E2A3C",
            Khaki="C8B484", Leather="24242C", Silver="C7CFD8", Olive="627A46",
            Orange="F08A38", Pink="F27EA0", Sky="74B9E8", Brown="6E452B"
        )
        self.colors["Brow"] = self.colors["Skin"] if "sunglasses" in self.extras else darker(self.colors["Hair"], .55)
        ts = [t for t, _, _ in PROFILE]
        ts = sorted(ts + [a + (b - a) * k / 3 for a, b in zip(ts, ts[1:]) for k in (1, 2)])     # more rings, so the waist bends softly and the head is round
        self.rings([[self.at(360 * j / N, t) for j in range(N)] for t in ts], "Skin")
        self.face()
        skirt = self.bottom == "skirt"
        if skirt:
            self.bottom = None
        self.clothes()
        if skirt:
            self.bottom = "skirt"
            self.skirt()
        self.hairdo()
        self.headwear()
        for e in self.extras:
            getattr(self, "x_" + e)()
        body = self.join("Body_Skirt" if skirt else "Body", (0, 0, 0))
        # skin and clothes get corners at the same heights, so one never shows through the other when they bend
        bm = bmesh.new()
        bm.from_mesh(body.data)
        for i in range(13):
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, self.z(-.1 + i * .05)), plane_no=(0, 0, 1))
        bm.to_mesh(body.data)
        bm.free()
        out = [body]
        fin = self.dorsal_fin()
        if fin:
            out.append(fin)
        out += self.eyes() + [self.jaw()]
        for s, side in ((-1, "R"), (1, "L")):
            out += [self.arm(s, side), self.leg_part(s, side)]
        return out

    def skirt(self):
        rows = [(.02, 1.06), (-.04, 1.1), (-.1, 1.17), (-.16, 1.24), (-.22, 1.31), (-.28, 1.38)]
        self.rings([[Vector((self.at(360 * j / N, max(t, -.14), o + (.025 - .025 * math.cos(j * math.pi / 2) if t < 0 else 0))[:2] + (self.z(t),)))
                     for j in range(N)] for t, o in rows], "Bottom")

    def dorsal_fin(self):
        """Starts above the back of a chair; separate part so GuestIsland can tuck it when lounging."""
        if not self.dorsal:
            return None
        t0, t1, k = .42, .93 if not (self.hair or self.hat) else .7, 7
        inner, outer = [], []
        for i in range(k + 1):
            u = i / k
            t = t0 + (t1 - t0) * u
            y = self.radius(t)[1]
            bulge = math.sin(math.pi * min(1, u * .92 + .06))
            depth = {"round": .24 * bulge, "spiky": (.32 if i % 2 else .13) * bulge, "low": .13 * bulge}[self.dorsal]
            inner.append((y * .9, self.z(t)))
            outer.append((y + depth, self.z(t)))
            if 0 < i < k:
                self.tube([(0, y * .98, self.z(t)), (0, y + depth * .9, self.z(t))], .016, "FinDark", 4)
        for i in range(k):
            self.plate([inner[i], outer[i], outer[i + 1], inner[i + 1]], .022, "Fin")
        tm = (t0 + t1) * .5
        return self.join("DorsalFin", (0, self.radius(tm)[1] * .85, self.z(tm)))

    def lip_line(self, drop=0):
        return [self.at(a, .515 - self.frown * .05 * (abs(a) / 68) ** 2.2, 1.05) + Vector((0, 0, drop)) for a in [i * 8.5 for i in range(-8, 9)]]

    def face(self):
        for s in (-1, 1):
            c, r = self.eye_pos(s)
            self.ball(c, r, "EyeWhite")
            self.ball(self.at(s * 6, .605, 1.02), .014, "SkinDark", sub=1)
            self.tube([self.at(s * a, t, 1.005) for a, t in ((88, .5), (98, .44), (92, .38))], .011, "SkinDark", 4)
        self.tube(self.lip_line(), .034, "Skin", 6)
        # the dark inside, seen only while the jaw is down
        line = self.lip_line()[2:-2]
        self.tube([p + Vector((0, .012, -.03)) for p in line], .024, "Mouth", 4)
        for a in (-36, -13, 13, 36):
            self.tube([self.at(a, .44, 1.0), self.at(a * .95, .41, 1.005), self.at(a * .8, .38, 1.0)], .009, "SkinDark", 4)

    def jaw(self):
        line = self.lip_line()
        self.tube([p + Vector((0, -.004, -.036)) for p in line], .024, "Skin", 5)
        self.tube([p + Vector((0, -.016, -.02)) for p in line[2:-2]], .012, "SkinDark", 4)
        c = self.at(0, .48, .6)
        return self.join("Jaw", c)

    def pupil(self, c, r, d, n=32):
        """A curved plate that follows the eyeball. A ball sunk into it would be cut off raggedly by the facets of the eye."""
        u = Vector((0, 0, 1)).cross(d).normalized()
        w = d.cross(u)
        rings = ((.35, 1.038), (.7, 1.034), (.92, 1.026), (1, 1.014), (1.02, .95))
        v, f = [c + d * r * 1.04], []
        for k, out in rings:
            for i in range(n):
                a = 2 * math.pi * i / n
                x, z = math.tan(math.radians(19.5) * k) * math.cos(a), math.tan(math.radians(21.5) * k) * math.sin(a)
                v.append(c + (d + u * x + w * z).normalized() * r * out)
        for i in range(n):
            j = (i + 1) % n
            f.append((0, 1 + i, 1 + j))
            f += [(1 + k * n + i, 1 + (k + 1) * n + i, 1 + (k + 1) * n + j, 1 + k * n + j) for k in range(len(rings) - 1)]
        o = self.mesh(v, f, "Black")
        front = sum((p.normal.dot(d) for p in o.data.polygons), 0)
        if front < 0:
            o.data.flip_normals()
        return o

    def eyes(self):
        out = []
        for s, side in ((-1, "R"), (1, "L")):
            c, r = self.eye_pos(s)
            self.pupil(c, r, Vector((-s * .12, -.86, -.12)).normalized())
            out.append(self.join("Pupil" + side, c))
            o = self.ball(c, r * 1.115, "Skin", sub=3)        # must clear the pupil, which stands out to 1.04
            bm = bmesh.new()
            bm.from_mesh(o.data)
            res = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=c, plane_no=(0, 0, 1), clear_inner=True)
            bmesh.ops.contextual_create(bm, geom=[g for g in res["geom_cut"] if isinstance(g, bmesh.types.BMEdge)])
            bm.to_mesh(o.data)
            bm.free()
            opened = 62 if self.lid is None else round(math.degrees(math.asin(self.lid))) + 8
            out.append(self.join(f"Lid{side}_{opened}_{self.tilt}", c))
            # a brow lies on a ball just outside the lid and turns around the same middle, so it slides over the eye
            out_by = 1.4 if "sunglasses" in self.extras else 1.3 if "glasses" in self.extras else 1.17       # in front of the glasses
            pts = []
            for i in range(13):
                u = i / 6 - 1
                x, z = .72 * u, .93 - .31 * u * u
                pts.append(c + Vector((x, -math.sqrt(1 - x * x - z * z), z)) * r * out_by)
            self.tube(pts, .025 * self.eye, "Brow", 5)
            out.append(self.join("Brow" + side, c))
        return out

    # ---- what only the bartender wears
    def x_vest(self):
        self.patch(.03, .315, 34, 326, 1.13, "Vest", 5, 22, .05)
        for s in (-1, 1):       # the front, cut away towards the collar
            self.patch(.03, .2, s * 10, s * 36, 1.14, "Vest", 4, 5, .05)
            self.patch(.2, .315, s * 23, s * 37, 1.14, "Vest", 3, 3, .05)
        self.shell(.02, .042, 1.15, "VestDark", 1)
        for t in (.075, .12, .165):
            self.ball(self.at(13, t, 1.17), .014, "Gold", sub=1)

    def x_towel(self):
        x = self.radius(.33)[0] * .74
        self.tube([(x, -self.radius(.2)[1] * 1.2, self.z(.17)), (x, -self.radius(.3)[1] * 1.12, self.z(.3)), (x * .98, -.03, self.z(.385)), (x, self.radius(.3)[1] * 1.12, self.z(.3)), (x, self.radius(.2)[1] * 1.2, self.z(.19))], .052, "White", 5)

    def limb(self, x, z, rows):
        """rows: (distance below the joint, radius, role of the stretch that ends here)"""
        n = 16
        rings = [[Vector((x + math.cos(2 * math.pi * j / n) * r, math.sin(2 * math.pi * j / n) * r, z - d)) for j in range(n)] for d, r, _ in rows]
        return self.rings(rings, rows[1][2], [q[2] for q in rows[1:]])

    def arm(self, s, side):
        x, z = s * (self.radius(.3)[0] * (1.0 if not self.top else 1.05) + .02), self.z(.3)
        size = max(self.h, .74)
        U, F = .30 * size, .27 * size
        long = self.top in ("hoodie", "chef", "suit")
        short = self.top in ("hawaii", "polo", "stripes")
        cloth = "Top" if long or short else "Fin"
        base = .078 if long or short else .06
        rows = [(-.05, base * .8, cloth), (-.02, base, cloth), (U * .25, base * 1.05, cloth), (U * .5, base * (1.25 if short else 1.0), cloth)]
        if short:
            rows += [(U * .5, .052, "Fin")]
        a = .068 if long else .052
        skin = "Top" if long else "Fin"
        rows += [(U * .72, a * 1.04, skin), (U - .035, a, skin), (U, a * 1.02, skin), (U + .035, a, skin), (U + F * .35, a * .98, skin), (U + F * .7, a * .9, skin)]
        if long:
            rows += [(U + F - .03, .07, "Top"), (U + F - .03, .075, "Top2"), (U + F, .077, "Top2"), (U + F, .04, "Fin")]
        rows += [(U + F + .01, .038, "Fin")]
        self.limb(x, z, rows)
        wrist = z - U - F
        if not long:
            k = F / .27
            self.plate([(.03, wrist + F * .9), (.115 * k, wrist + F * .78), (.08 * k, wrist + F * .6), (.12 * k, wrist + F * .42), (.07 * k, wrist + F * .3), (.02, wrist + F * .12)], .02, "FinDark")
            self.parts[-1].data.transform(Matrix.Translation((x, 0, 0)))
        g = .85 + .15 * size
        self.ball((x, 0, wrist - .055 * g), .064 * g, "Fin", (.46, 1, 1.15), 1)
        for i, y in enumerate((-.04, 0, .04)):
            n = (.105 if i == 1 else .088) * g
            tip = Vector((x - s * .02, y * 1.45 * g, wrist - .1 * g - n))
            self.cone((x, y * g, wrist - .085 * g), tip, .025 * g, .017 * g, "Fin", 6)
            self.ball(tip, .019 * g, "FinDark", sub=1)
        tip = Vector((x - s * .02, -.1 * g, wrist - .095 * g))
        self.cone((x, -.045 * g, wrist - .03 * g), tip, .026 * g, .018 * g, "Fin", 6)
        self.ball(tip, .02 * g, "FinDark", sub=1)
        return self.join(f"Arm{side}_{round(U * 1000)}_{round(F * 1000)}", (x, 0, z))

    def leg_part(self, s, side):
        hw = self.radius(0)[0]
        x, z = s * hw * .52, self.H - .1
        T = (z - ANKLE) * .52
        S = z - ANKLE - T
        top, end = hw * .5, z - .075
        if self.bottom == "pants":
            rows = [(-.06, top * .9, "Bottom"), (-.02, top, "Bottom"), (.04, top * .98, "Bottom"), (T * .4, top * .9, "Bottom"), (T * .75, .096, "Bottom"), (T - .04, .09, "Bottom"), (T, .09, "Bottom"),
                    (T + .04, .087, "Bottom"), (T + S * .5, .084, "Bottom"), (end - .02, .088, "Bottom"), (end - .02, .045, "Skin"), (z - .05, .048, "Skin")]
        elif self.bottom == "shorts":
            rows = [(-.06, top * .9, "Bottom"), (-.02, top, "Bottom"), (.04, top * 1.02, "Bottom"), (T * .45, .128, "Bottom"), (T * .72, .13, "Bottom"), (T * .72, .062, "Skin"), (T - .035, .06, "Skin"),
                    (T, .062, "Skin"), (T + .035, .058, "Skin"), (T + S * .4, .06, "Skin"), (T + S * .8, .05, "Skin"), (z - .05, .05, "Skin")]
        else:
            rows = [(-.06, .07, "Skin"), (0, .078, "Skin"), (T * .5, .07, "Skin"), (T - .035, .062, "Skin"), (T, .062, "Skin"), (T + .035, .058, "Skin"), (T + S * .4, .06, "Skin"), (T + S * .8, .05, "Skin"), (z - .05, .05, "Skin")]
        self.limb(x, z, rows)
        if self.shoes:
            self.ball((x, -.06, .05), .1, "Shoes", (.95, 1.7, .6), 1)
        else:
            self.cone((x, 0, .02), (x, 0, .12), .06, .045, "Fin", 7)
            toes = [(-.05, .07), (-.06, -.05), (-.105, -.19), (-.045, -.17), (0, -.235), (.045, -.17), (.105, -.19), (.06, -.05), (.05, .07)]
            foot = self.plate([(a + x + s * .015, b) for a, b in toes], .035, "Fin", "XY")
            foot.data.transform(Matrix.Translation((0, 0, .028)))
        return self.join(f"Leg{side}_{round(T * 1000)}_{round(S * 1000)}", (x, 0, z))


    # ---- extended outfits, hair, headwear & seaside accessories for the expanded island cast
    def clothes(self):
        t = self.top
        if t == "overalls":
            self.shell(-.03, .36, 1.065, "Top2", 4)
            self.patch(-.03, .28, -52, 52, 1.11, "Top", 4, 6)
            for s in (-1, 1):
                self.tube([self.at(s * 34, .27, 1.09), self.at(s * 44, .36, 1.05),
                           self.at(s * 90, .385, 1.05), self.at(s * 145, .28, 1.09)], .026, "Top")
                self.ball(self.at(s * 32, .26, 1.12), .022, "Gold", sub=1)
            self.patch(.08, .18, -22, 22, 1.14, "Top", 2, 3)
            return
        if t == "poncho":
            self.shell(-.06, .37, 1.15, "Top", 6, ["Top", "Top2", "Yellow", "Top", "Top2", "Coral"])
            for i in range(16):
                self.ball(self.at(i * 22.5, -.07, 1.16), .024, "Cream", sub=1)
            return
        if t == "biker":
            self.shell(-.03, .36, 1.08, "Top", 4)
            for s in (-1, 1):
                self.plate_on(s * 22, .30, (.14, .05, .13), "Top", s * 22)
                self.ball(self.at(s * 28, .31, 1.13), .016, "Silver", sub=1)
            self.tube([self.at(-14, .32, 1.10), self.at(6, .04, 1.10)], .014, "Silver", 4)
            return
        if t == "wetsuit":
            self.shell(-.03, .36, 1.07, "Top", 4)
            self.patch(.12, .24, -65, 65, 1.095, "Top2", 2, 6)
            self.tube([self.at(0, .35, 1.10), self.at(0, .06, 1.10)], .012, "Yellow", 4)
            return
        if t == "safari":
            self.shell(-.03, .36, 1.065, "Top2", 4)
            self.patch(-.02, .35, 22, 338, 1.10, "Top", 4, 10)
            for s in (-1, 1):
                self.plate_on(s * 28, .20, (.11, .04, .10), "Top")
                self.ball(self.at(s * 28, .23, 1.13), .013, "Brown", sub=1)
            return
        if t == "tracksuit":
            self.shell(-.03, .36, 1.07, "Top", 4)
            for s in (-1, 1):
                self.tube([self.at(0, .14, 1.10), self.at(s * 55, .28, 1.10)], .030, "Top2", 5)
            self.tube([self.at(0, .36, 1.09), self.at(0, .03, 1.09)], .012, "White", 4)
            return
        super().clothes()

    def hairdo(self):
        h = self.hair
        if h == "bun":
            self.shell(.86, 1.0, 1.15, "Hair", 3)
            self.patch(.68, .89, 75, 285, 1.14, "Hair", 3, 8, .10)
            self.ball((0, .07, self.z(1.0) + .12), .13, "Hair", (1.05, 1.0, .92), 1)
            self.tube([Vector((math.cos(a) * .11, .07 + math.sin(a) * .11, self.z(1.0) + .06)) for a in [i * math.pi / 6 for i in range(13)]], .018, "Coral", 4)
            return
        if h == "spacebuns":
            self.shell(.86, 1.0, 1.15, "Hair", 3)
            self.patch(.70, .89, 75, 285, 1.14, "Hair", 3, 8, .10)
            for s in (-1, 1):
                self.ball((s * .20, .02, self.z(.99) + .11), .115, "Hair", (1, 1, 1), 1)
                self.ball((s * .17, .02, self.z(.99) + .04), .055, "Teal", sub=1)
            return
        if h == "spiky_rock":
            self.shell(.84, 1.0, 1.15, "Hair", 3)
            for i in range(11):
                a = math.radians(-110 + i * 22)
                for row, elev in ((0, .95), (1, .84)):
                    d = Vector((math.sin(a) * .75, math.cos(a) * .45 + .15, .85 - row * .25)).normalized()
                    base = Vector((math.sin(a) * .12, math.cos(a) * .08, self.z(elev)))
                    self.cone(base, base + d * (.24 - row * .04), .068, .010, "Hair", 5, .7)
            return
        if h == "bangs":
            self.shell(.85, 1.0, 1.15, "Hair", 3)
            self.patch(.55, .89, 70, 290, 1.15, "Hair", 4, 8, .11)
            self.patch(.76, .92, -62, 18, 1.18, "Hair", 2, 5, .10)
            return
        super().hairdo()

    def headwear(self):
        z, r = self.z(.87), self.radius(.87)[0] * 1.12
        k = self.hat
        if k == "captain":
            self.cone((0, 0, z - .01), (0, 0, z + .09), r * 1.04, r * 1.08, "Navy", 12)
            self.cone((0, 0, z + .09), (0, 0, z + .21), r * 1.08, r * 1.24, "White", 12)
            self.ball((0, -r * 1.10, z + .01), r * .92, "Black", (.95, 1.0, .10))
            self.box((0, -r * 1.10, z + .11), (.08, .04, .06), "Gold")
            return
        if k == "visor":
            self.cone((0, 0, z - .01), (0, 0, z + .065), r * 1.07, r * 1.07, "Hat", 14)
            self.ball((0, -r * 1.18, z + .005), r * .96, "Hat", (1.0, 1.05, .09))
            return
        if k == "beret":
            for dx, dz, rad in ((.05, .10, r * 1.32), (.07, .14, r * 1.18)):
                self.ball((dx, .02, z + dz), rad, "Hat", (1.05, 1.0, .36))
            self.cone((.08, .02, z + .20), (.11, .02, z + .27), .018, .010, "Hat", 6)
            return
        if k == "backcap":
            self.ball((0, 0, z), r * 1.06, "Hat", (1, 1, .95))
            self.ball((0, r * 1.15, z + .015), r * .90, "Hat", (.95, 1, .09))
            self.ball((0, 0, z + r), .028, "Yellow", sub=1)
            return
        if k == "headscarf":
            self.shell(.82, 1.0, 1.18, "Hat", 4)
            self.patch(.55, .86, 65, 295, 1.18, "Hat", 4, 8, .12)
            for a in (-42, 0, 42):
                self.ball(self.at(a, .91, 1.21), .030, "Yellow", sub=1)
            return
        if k == "pith":
            self.cone((0, 0, z - .02), (0, 0, z + .03), r * 1.75, r * 1.55, "Hat", 14)
            self.ball((0, 0, z + .04), r * 1.08, "Hat", (1.0, 1.06, .88))
            self.cone((0, 0, z + .025), (0, 0, z + .075), r * 1.12, r * 1.10, "Brown", 12)
            return
        if k == "sunflower_hat":
            self.cone((0, 0, z), (0, 0, z + .035), r * 2.25, r * 2.08, "Hat", 14)
            self.cone((0, 0, z + .03), (0, 0, z + .20), r * 1.08, r * .86, "Hat", 12)
            self.cone((0, 0, z + .035), (0, 0, z + .085), r * 1.12, r * 1.10, "Teal", 12)
            fx, fy, fz = .19, -.16, z + .08
            for i in range(6):
                a = math.radians(i * 60)
                self.ball((fx + math.cos(a) * .042, fy + math.sin(a) * .042, fz), .028, "White", sub=1)
            self.ball((fx, fy, fz + .012), .026, "Yellow", sub=1)
            return
        if k == "flatcap":
            self.ball((0, .03, z + .05), r * 1.18, "Hat", (1.05, 1.15, .48))
            self.ball((0, -r * 1.05, z + .01), r * .88, "Hat", (.92, .85, .10))
            return
        if k == "beanie":
            self.cone((0, 0, z - .02), (0, 0, z + .07), r * 1.10, r * 1.10, "Hat", 14)
            self.ball((0, .05, z + .11), r * 1.06, "Hat", (1.0, 1.16, .95))
            self.ball((0, .15, z + .24), .068, "Hat", sub=1)
            return
        if k == "sweatband":
            self.cone((0, 0, z - .03), (0, 0, z + .045), r * 1.06, r * 1.06, "Hat", 14)
            self.cone((0, 0, z - .005), (0, 0, z + .020), r * 1.08, r * 1.08, "White", 14)
            return
        if k == "headband_flower":
            self.cone((0, 0, z - .02), (0, 0, z + .035), r * 1.15, r * 1.15, "Hat", 14)
            fx, fy, fz = -.22, -.12, z + .02
            for i in range(6):
                a = math.radians(i * 60)
                self.ball((fx, fy + math.cos(a) * .042, fz + math.sin(a) * .042), .028, "White", sub=1)
            self.ball((fx - .015, fy, fz), .026, "Yellow", sub=1)
            return
        super().headwear()

    def x_beard(self):
        for a in range(-56, 57, 16):
            r = .062 - abs(a) * .0004
            self.ball(self.at(a, .44 - (1 - abs(a) / 70) * .06, 1.14), r, "Hair", (1.0, .9, 1.25), 1)
        self.ball(self.at(0, .35, 1.16), .075, "Hair", (1.1, .9, 1.2), 1)

    def x_neckerchief(self):
        self.shell(.32, .37, 1.12, "Red", 1)
        self.cone(self.at(0, .33, 1.14), self.at(0, .17, 1.16), .075, .012, "Red", 4, .5)

    def x_snorkel(self):
        z, r = self.z(.86), self.radius(.86)[1]
        self.box((0, -r * 1.05, z), (.34, .09, .14), "Teal")
        self.box((0, -r * 1.12, z), (.28, .04, .10), "Sky")
        self.tube([(0.19, -r * .85, z), (0.24, -r * .2, z + .05), (0.24, .05, z + .34), (0.18, .08, z + .40)], .022, "Yellow", 6)

    def x_round_shades(self):
        for s in (-1, 1):
            c, r = self.eye_pos(s)
            self.ball(c + Vector((0, -r * .88, 0)), r * .92, "Orange", (1.0, .28, 1.0), 1)
            pts = [c + Vector((math.cos(a) * r * .96, -r * .92, math.sin(a) * r * .96)) for a in [i * math.pi / 12 for i in range(25)]]
            self.tube(pts, .016, "Gold", 4)

    def x_lifeguard(self):
        self.plate_on(0, .20, (.14, .03, .042), "White")
        self.plate_on(0, .20, (.042, .03, .14), "White")
        for s in (-1, 1):
            self.tube([self.at(s * 28, .35, 1.10), self.at(0, .14, 1.13)], .009, "Yellow", 4)
        self.box(self.at(0, .12, 1.16), (.055, .04, .035), "Yellow")

    def x_scarf(self):
        self.shell(.31, .38, 1.14, "Red", 2)
        self.tube([self.at(22, .33, 1.14), self.at(26, .20, 1.16), self.at(24, .07, 1.16)], .036, "Red", 5)

    def x_cateye(self):
        for s in (-1, 1):
            c, r = self.eye_pos(s)
            self.box(c + Vector((s * .01, -r * .98, 0)), (r * 2.1, .07, r * 1.45), "Black", 0, -s * 14)
            self.box(c + Vector((s * r * .85, -r * .99, r * .52)), (.06, .06, .04), "Gold", 0, -s * 14)

    def x_headphones(self):
        self.tube([self.at(a, .35, 1.14) for a in range(70, 291, 22)], .024, "Black", 5)
        for s in (-1, 1):
            self.ball(self.at(s * 54, .31, 1.18), .068, "Yellow", (.75, 1.0, 1.0), 1)
            self.ball(self.at(s * 54, .31, 1.14), .055, "Black", (.75, 1.0, 1.0), 1)

    def x_beads(self):
        for i in range(11):
            a = -75 + i * 15
            self.ball(self.at(a, .34 - .05 * math.cos(math.radians(a)), 1.12), .030, "Coral" if i % 2 == 0 else "Cream", sub=1)

    def x_camera(self):
        for s in (-1, 1):
            self.tube([self.at(s * 34, .35, 1.10), self.at(s * 12, .16, 1.14)], .010, "Black", 4)
        p = self.at(0, .14, 1.18)
        self.box(p, (.18, .08, .11), "Black")
        self.box(p + Vector((0, 0, .055)), (.18, .08, .025), "Silver")
        self.cone(p + Vector((0, -.04, 0)), p + Vector((0, -.10, 0)), .044, .038, "Silver", 10)
        self.cone(p + Vector((0, -.09, 0)), p + Vector((0, -.11, 0)), .030, .028, "Black", 10)

    def x_aviators(self):
        for s in (-1, 1):
            c, r = self.eye_pos(s)
            self.ball(c + Vector((0, -r * .92, -.01)), r * .98, "Black", (1.05, .32, 1.02), 1)
            pts = [c + Vector((math.cos(a) * r * 1.02, -r * .95, -.01 + math.sin(a) * r * 1.00)) for a in [i * math.pi / 12 for i in range(25)]]
            self.tube(pts, .014, "Gold", 4)

    def x_lei(self):
        cols = ("Pink", "Yellow", "Coral", "White", "Teal")
        for i in range(13):
            a = -84 + i * 14
            self.ball(self.at(a, .33 - .06 * math.cos(math.radians(a)), 1.14), .044, cols[i % len(cols)], (1, .7, 1), 1)

    def x_waist_apron(self):
        self.patch(-.22, .05, -55, 55, 1.16, "White", 4, 6)
        self.shell(.03, .065, 1.14, "Denim", 1)
        self.patch(-.10, -.02, -22, 22, 1.20, "Denim", 1, 3)

    def x_floatie(self):
        pts = [self.at(a, .02, 1.38) for a in range(0, 361, 18)]
        self.tube(pts, .095, "Yellow", 8)
        for a in (0, 90, 180, 270):
            self.ball(self.at(a, .02, 1.48), .042, "Coral", sub=1)

Fish = Guest
_cast = {}
exec(compile("CAST = [" + _text.split("\nCAST = [")[1].split("\nbuilt = []")[0], _src, "exec"), globals(), _cast)
CAST = [f for f in _cast["CAST"] if f.name.startswith("Guest") or f.name in ("Chef", "Waiter")] + [      # the staff bends the same way
    Guest("Bartender", "C9785F", "F6CDB0", "polo", "F7F3E8", "F7F3E8", botc="2E3140", belt="1E1E24", hair="slick", hairc="3A1F14", extras=("vest", "bowtie", "towel"), w=.98, h=1.03, leg=1.0, lid=.4, tilt=8, shoes="1E1E24", frown=-.6),
    # the shop in the village: who stands behind the counter, and who drives the van
    Guest("Shopkeeper", "7FB58A", "DDF0D8", "stripes", "F7F3E8", "2BB3A3", botc="3F4A5A", belt="222222", hair="bob", hairc="C9652B", extras=("apron", "glasses"), w=1.02, belly=.04, h=.97, leg=.94, lid=.4, shoes="3A2B20", frown=-1.2),
    # a few more faces, so nobody has a twin in the same restaurant
    Guest("Guest_Dad", "C77B4A", "F2C9A0", "polo", "2F6DB5", "F7F3E8", "shorts", "D9C9A0", hat="cap", hatc="2F6DB5", w=1.06, belly=.06, h=.98, leg=.92, lid=.35, shoes="F7F3E8"),
    Guest("Guest_Mum", "D98FB0", "FBDCE8", "dress", "2BB3A3", bottom="skirt", botc="2BB3A3", hair="pony", hairc="6B3A22", extras=("lashes",), w=.94, h=.96, leg=.98, lid=.4, shoes="F2C14E", frown=-1.2),
    Guest("Guest_Boy", "7CC4D9", "D8F2F8", "stripes", "E5484D", "F7F3E8", "shorts", "34405A", hat="cap", hatc="FFC62E", h=.7, leg=.58, w=.84, eye=1.05, frown=-1.4, dorsal="low"),
    Guest("Guest_Grandpa", "A3B08A", "DCE4CC", "polo", "C9A24B", "F7F3E8", botc="6B5A48", belt="3A2B20", hair="bald", hairc="E9E9EE", extras=("glasses", "moustache"), h=.9, leg=.82, w=1.02, belly=.05, lid=.45, tilt=-10, shoes="3A2B20"),
    Guest("Guest_Painter", "E0B24A", "FBE7B0", "stripes", "2A2A33", "F7F3E8", botc="4A5568", hair="bob", hairc="C8323C", w=.92, h=1.0, leg=1.02, lid=.5, shoes="8A4A5E", frown=.4),
    Guest("Guest_Sailor", "6F8FC4", "CFDDF5", "hawaii", "FF7FA8", "FFE08A", "shorts", "F7F3E8", hair="slick", hairc="2B2320", extras=("sunglasses",), w=.98, h=1.02, leg=.98, frown=-1.0),
    # 15 new varied islanders & visitors
    Guest("Guest_Captain", "4B779E", "A8CBE8", "suit", "1F3452", "F7F3E8", "pants", "F7F3E8", belt="1F3452", hairc="F2F2F5", hat="captain", extras=("beard", "neckerchief"), w=1.08, belly=.07, h=.98, leg=.92, lid=.35, shoes="1F242D", frown=-.8),
    Guest("Guest_Diver", "E86F4A", "FFC4AE", "wetsuit", "262B33", "2BB3A3", "shorts", "262B33", extras=("snorkel",), dorsal="spiky", w=.94, h=1.04, leg=1.04, lid=.25, shoes="2BB3A3", frown=-1.4),
    Guest("Guest_Hippie", "68B88C", "C2F0D5", "poncho", "E85D4A", "F7C948", "pants", "4E6B8A", hair="long", hairc="B85D2E", hat="headband_flower", hatc="2BB3A3", extras=("round_shades",), w=.90, h=1.08, leg=1.06, lid=.2, shoes="6E452B", frown=-1.6),
    Guest("Guest_Lifeguard", "D6893A", "F9D29D", "tank", "E5484D", "F7F3E8", "shorts", "E5484D", hat="visor", hatc="E5484D", extras=("lifeguard", "sunglasses"), w=1.10, h=1.06, leg=1.04, lid=.3, shoes="F7F3E8", frown=-1.0),
    Guest("Guest_Parisian", "B68CC9", "E7D2F2", "stripes", "F7F3E8", "282832", "skirt", "282832", hair="bob", hairc="231E20", hat="beret", hatc="C92E3A", extras=("scarf", "cateye", "lashes"), w=.88, h=1.02, leg=1.06, lid=.48, shoes="C92E3A", frown=.3),
    Guest("Guest_Skater", "38B2B8", "A8EAEE", "hoodie", "627A46", "F7C948", "shorts", "3E3A36", hat="backcap", hatc="F08A38", extras=("headphones",), w=.93, h=.90, leg=.94, eye=1.06, lid=.28, shoes="F7F3E8", frown=-1.2),
    Guest("Guest_Nonna", "E4A57E", "FBE0CC", "dress", "C45D41", "F7F3E8", "skirt", "C45D41", hair="bun", hairc="E8E6E2", hat="headscarf", hatc="2F6DB5", extras=("glasses", "beads"), w=1.06, belly=.06, h=.84, leg=.76, lid=.35, tilt=-12, shoes="5C3A21", frown=-1.0),
    Guest("Guest_Photo", "7D9B6E", "CCE0BE", "safari", "C8B484", "F7F3E8", "shorts", "9E8B60", belt="5C3A21", hat="pith", hatc="D6C394", extras=("camera", "moustache"), hairc="4A3525", w=.96, h=1.04, leg=1.02, lid=.38, shoes="5C3A21", frown=-.6),
    Guest("Guest_Rockstar", "8A5A8E", "D6B2DA", "biker", "22222A", "C7CFD8", "pants", "1B1B22", belt="C7CFD8", hair="spiky_rock", hairc="231F26", extras=("aviators",), dorsal="spiky", w=.92, h=1.08, leg=1.10, lid=.3, tilt=14, shoes="16161C", frown=.8),
    Guest("Guest_Gardener", "8EB85C", "D5EDB4", "overalls", "3B5E8C", "F7C948", "pants", "3B5E8C", hat="sunflower_hat", hatc="E6C36A", w=1.04, belly=.05, h=.94, leg=.90, lid=.25, shoes="6E452B", frown=-1.5),
    Guest("Guest_Festival", "F0AE3E", "FFE2A8", "tank", "E85D4A", "F7F3E8", "skirt", "2BB3A3", hair="spacebuns", hairc="4A2438", extras=("lei", "lashes"), w=.92, h=.98, leg=1.02, eye=1.04, lid=.32, shoes="F7C948", frown=-1.6),
    Guest("Guest_Jogger", "5FA4D6", "C2E2FA", "tracksuit", "2F6DB5", "F7C948", "shorts", "26354A", hair="afro", hairc="2B211C", hat="sweatband", hatc="E5484D", w=.94, h=1.05, leg=1.08, lid=.22, shoes="F7F3E8", frown=-1.1),
    Guest("Guest_Baker", "D9B67A", "F7E6C4", "polo", "F7F3E8", "3B5E8C", "pants", "46566B", hat="flatcap", hatc="6E452B", hairc="5C3A21", extras=("waist_apron", "moustache"), w=1.12, belly=.09, h=.92, leg=.86, lid=.30, shoes="3A2B20", frown=-1.2),
    Guest("Guest_Indie", "8FA3B3", "D2E0EB", "stripes", "2B2B33", "7E2A3C", "skirt", "1F1F26", hair="bangs", hairc="1C1A22", hat="beanie", hatc="7E2A3C", extras=("lashes",), w=.88, h=1.00, leg=1.04, lid=.52, tilt=10, shoes="1A1A20", frown=.9),
    Guest("Guest_BeachKid", "F27C8E", "FFD0D8", "stripes", "2BB3A3", "F7F3E8", "shorts", "2BB3A3", hat="bucket", hatc="F7C948", extras=("floatie",), w=.84, h=.64, leg=.54, eye=1.10, frown=-1.7, dorsal="low", shoes="E5484D"),
]

_only = os.environ.get("ONLY", "").split()      # names, to make just these
for guest in [g for g in CAST if not _only or g.name in _only]:
    objs = guest.build()
    dress(objs, weighted=False)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, guest.name + ".fbx"), use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", bake_anim=False)
    print(f"MODEL {guest.name}: {' '.join(o.name for o in objs)}, {sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)} tris")
    for o in objs:
        me = o.data
        bpy.data.objects.remove(o)
        bpy.data.meshes.remove(me)
print("DONE", len(CAST), "guests")
