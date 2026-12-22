"""First-person player bodies (jointed limbs, a Head with EyelidR/L the local camera hides) and the serving tray.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_player.py -- <fbx_dir> <skins_dir>
Every part is its own object with its origin on the joint, hanging straight down.
The game poses them (see WaiterBody.cs), so there is no armature.
Chef_FP and Bartender_FP share Waiter_FP's exact part names and joint origins so WaiterBody can swap skins at runtime.
"""
import os

# Reuse the character toolkit, but not its cast or previews.
_src = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_characters.py")
with open(_src, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nCAST = [")[0], _src, "exec"))

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from surfaces import dress  # noqa: E402

UPPER, FORE, THIGH, SHIN = .34, .34, .33, .30
BODY_EXTRAS = ("apron", "bowtie", "vest", "towel")
HEAD_EXTRAS = ("moustache",)


class PlayerFish(Fish):
    def done(self, name, origin):
        """Parts are modelled around their joint, then moved into place."""
        for p in self.parts:
            p.data.transform(Matrix.Translation(origin))
        return self.join(name, origin)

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
        self.tube([(x, -self.radius(.2)[1] * 1.2, self.z(.17)), (x, -self.radius(.3)[1] * 1.12, self.z(.3)), (x * .98, -.03, self.z(.385)),
                   (x, self.radius(.3)[1] * 1.12, self.z(.3)), (x, self.radius(.2)[1] * 1.2, self.z(.19))], .052, "White", 5)

    def build(self):
        self.colors["Vest"], self.colors["VestDark"] = "1F6E73", "17474D"
        ts = [t for t, _, _ in PROFILE if t < .3] + [.34]  # ends inside the shirt: there is no neck to look down on
        self.rings([[self.at(360 * j / N, t) for j in range(N)] for t in ts], "Skin")
        self.clothes()
        for e in self.extras:
            if e in BODY_EXTRAS:
                getattr(self, "x_" + e)()
        out = [self.join("Body", (0, 0, 0))]
        for s, side in ((-1, "R"), (1, "L")):
            out += self.arm_parts(s, side) + self.leg_parts(s, side)
        return out + self.head_part()

    def head_part(self):
        """Everything above the collar, pivoting on the neck. The owner's camera hides it, everyone else sees it."""
        ts = [.34] + [t for t, _, _ in PROFILE if t > .34]  # starts where Body ends, inside the shirt
        self.rings([[self.at(360 * j / N, t) for j in range(N)] for t in ts], "Skin")
        self.face()
        self.dorsal_fin()
        self.hairdo()
        self.headwear()
        for e in self.extras:
            if e in HEAD_EXTRAS:
                getattr(self, "x_" + e)()
        out = [self.join("Head", (0, 0, self.z(.34)))]
        for side, x in (("R", -1), ("L", 1)):
            # as the guests' lids (make_guests.py): the top half of a ball just outside the eye, turning around its middle
            c, r = self.eye_pos(x)
            o = self.ball(c, r * 1.115, "Skin", sub=3)        # must clear the pupil, which stands out to 1.04
            bm = bmesh.new()
            bm.from_mesh(o.data)
            res = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=c, plane_no=(0, 0, 1), clear_inner=True)
            bmesh.ops.contextual_create(bm, geom=[g for g in res["geom_cut"] if isinstance(g, bmesh.types.BMEdge)])
            bm.to_mesh(o.data)
            bm.free()
            out.append(self.join("Eyelid" + side, c))
        return out

    def arm_parts(self, s, side):
        o = Vector((s * (self.radius(.3)[0] * 1.05 + .02), 0, self.z(.3)))
        self.cone((0, 0, .05), (0, 0, -.17), .07, .104, "Top", 9)
        self.cone((0, 0, -.15), (0, 0, -.18), .109, .112, "White", 9)
        self.cone((0, 0, 0), (0, 0, -UPPER), .058, .05, "Fin", 8)
        self.ball((0, 0, -UPPER), .052, "Fin", sub=1)
        r = [self.done("UpperArm" + side, o)]

        o = o + Vector((0, 0, -UPPER))
        self.cone((0, 0, 0), (0, 0, -FORE), .05, .036, "Fin", 8)
        self.plate([(.02, -.03), (.12, -.07), (.085, -.12), (.125, -.17), (.075, -.21), (.09, -.25), (.02, -.28)], .02, "FinDark")
        self.cone((0, 0, -.275), (0, 0, -.32), .046, .044, "Vest" if "vest" in self.extras else "Red", 8)
        r.append(self.done("Forearm" + side, o))

        o = o + Vector((0, 0, -FORE))
        self.ball((0, 0, -.065), .07, "Fin", (1, .42, 1.2))
        r.append(self.done("Hand" + side, o))
        for i, x in enumerate((-.043, 0, .043)):
            n = .105 if i == 1 else .09
            self.cone((0, 0, .02), (x * .25, 0, -n), .026, .017, "Fin", 6)
            self.ball((x * .25, 0, -n), .019, "FinDark", sub=1)
            r.append(self.done(f"Finger{side}{i + 1}", o + Vector((x, 0, -.13))))
        tip = Vector((s * .045, -.02, -.07))
        self.cone((-s * .015, 0, .01), tip, .027, .018, "Fin", 6)
        self.ball(tip, .02, "FinDark", sub=1)
        r.append(self.done("Thumb" + side, o + Vector((s * .055, -.005, -.05))))
        return r

    def leg_parts(self, s, side):
        o = Vector((s * self.radius(0)[0] * .52, 0, self.H - .1))
        self.cone((0, 0, .05), (0, 0, -THIGH), .125, .098, "Bottom", 9)
        self.ball((0, 0, -THIGH), .097, "Bottom", sub=1)
        r = [self.done("Thigh" + side, o)]
        o = o + Vector((0, 0, -THIGH))
        self.cone((0, 0, 0), (0, 0, -.27), .097, .088, "Bottom", 9)
        self.cone((0, 0, -.255), (0, 0, -.28), .096, .096, "SkinDark", 9)
        self.cone((0, 0, -.25), (0, 0, -SHIN), .045, .05, "Fin", 7)
        r.append(self.done("Shin" + side, o))
        o = o + Vector((0, 0, -SHIN))
        self.ball((0, 0, -.01), .058, "Fin", (1, 1.1, .8), 1)
        toes = [(-.055, .08), (-.066, -.06), (-.118, -.215), (-.05, -.19), (0, -.265), (.05, -.19), (.118, -.215), (.066, -.06), (.055, .08)]
        foot = self.plate([(a + s * .015, b) for a, b in toes], .035, "Fin", "XY")
        foot.data.transform(Matrix.Translation((0, 0, -.044)))
        for a, b in ((-.085, -.15), (0, -.19), (.085, -.15)):
            self.tube([(a * .5 + s * .015, -.05, -.02), (a + s * .015, b, -.022)], .009, "FinDark", 4)
        r.append(self.done("Foot" + side, o))
        return r


def tray():
    f = Fish("Tray", "AEB8C2", "AEB8C2")
    f.colors.update(Rim="D5DCE2", Steel="AEB8C2", Mat="2B8F86", MatDark="23776F")
    n = 40

    def ring(r, z):
        r *= 1.25
        return [Vector((math.cos(2 * math.pi * j / n) * r, math.sin(2 * math.pi * j / n) * r, z)) for j in range(n)]
    f.rings([ring(.22, 0), ring(.272, .004), ring(.305, .032), ring(.305, .036), ring(.296, .036), ring(.27, .014), ring(.262, .0135)],
            "Steel", ["Steel", "Steel", "Rim", "Rim", "Rim", "Rim"])
    f.rings([ring(.262, .006), ring(.262, .014), ring(.17, .0142), ring(.16, .0142), ring(.02, .0144)], "Mat", ["Mat", "Mat", "MatDark", "Mat"])
    return [f.join("ServingTray", (0, 0, 0))]


def export(name, objs, dest=OUT):
    dress(objs)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(dest, name + ".fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", bake_anim=False)
    print(f"MODEL {name}: {len(objs)} parts, {sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)} tris")
    for o in objs:
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.meshes.remove(me)


export("Waiter_FP", PlayerFish("WaiterFP", "9C8A4E", "D9CC98", "polo", "E5484D", "FFFFFF", botc="33333F", belt="222222",
                               hat="cap", extras=("apron", "bowtie"), lid=.45).build())
export("Chef_FP", PlayerFish("ChefFP", "5E93A8", "B9DCE3", "chef", "F7F3E8", "E5484D", botc="46566B",
                             hat="chef", hatc="F7F3E8", hairc="2B2320", extras=("apron", "moustache"), lid=.25, tilt=16).build(), PREVIEW)
export("Bartender_FP", PlayerFish("BartenderFP", "C9785F", "F6CDB0", "polo", "F7F3E8", "F7F3E8", botc="2E3140", belt="1E1E24",
                                  hair="slick", hairc="3A1F14", extras=("vest", "bowtie", "towel"), lid=.4, tilt=8, frown=-.6).build(), PREVIEW)
export("ServingTray", tray())
