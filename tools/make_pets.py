"""
Electric Ride Simulator - pet models (Blender, bpy 5.x).

Builds the three companions of the pet shop - a dog, a cat and a rabbit - as stylised,
original models and exports them in the same compact binary format as the scooters:

    Assets/Resources/ElectricRide/Pets/<species>.bytes

Each animal is made of rigid parts that the game animates (body, head, tail, four legs),
modelled with Blender's skin modifier and a subdivision surface for smooth, organic shapes.
Joints overlap so no gap shows when a part turns. The pivots are stored in the file
("pivot_<part>"). Materials are named slots coloured by the game for each coat:
fur, fur2 (muzzle, paws, belly marks), nose, eye, inner (ears), collar, tag.

Usage (from the repository root, with the bpy virtual environment):
    python tools/make_pets.py                     # all three
    python tools/make_pets.py dog --preview out.png
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import make_scooters as MS  # noqa: E402  (export, Builder, preview helpers)

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "ElectricRide", "Pets")

PET_MATERIALS = {
    # name: (base colour, metallic, roughness, emission)
    "fur": ((0.75, 0.52, 0.25), 0.0, 0.8, 0),
    "fur2": ((0.95, 0.88, 0.75), 0.0, 0.8, 0),
    "nose": ((0.03, 0.025, 0.025), 0.0, 0.35, 0),
    "eye": ((0.02, 0.015, 0.01), 0.0, 0.05, 0),
    "inner": ((0.85, 0.55, 0.55), 0.0, 0.6, 0),
    "collar": ((0.8, 0.1, 0.12), 0.0, 0.45, 0),
    "tag": ((0.85, 0.65, 0.2), 1.0, 0.25, 0),
}


def make_materials():
    for name, (col, metal, rough, emit) in PET_MATERIALS.items():
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        p = m.node_tree.nodes["Principled BSDF"]
        p.inputs["Base Color"].default_value = (*col, 1)
        p.inputs["Metallic"].default_value = metal
        p.inputs["Roughness"].default_value = rough


def select_only(obj):
    vl = bpy.context.view_layer
    for o in vl.objects:
        o.select_set(False)
    vl.objects.active = obj
    obj.select_set(True)


def skin(name, points, edges, radii, root=0, subdiv=2):
    """Organic tube through 'points' (Blender space) with a radius (rx, ry) per point."""
    me = bpy.data.meshes.new(name)
    me.from_pydata([Vector(p) for p in points], edges, [])
    obj = MS.link(bpy.data.objects.new(name, me))
    mod = obj.modifiers.new("skin", "SKIN")
    mod.use_smooth_shade = True
    mod.branch_smoothing = 0.6
    layer = obj.data.skin_vertices[0].data
    for i, r in enumerate(radii):
        layer[i].radius = r if isinstance(r, tuple) else (r, r)
        layer[i].use_root = i == root
    sub = obj.modifiers.new("sub", "SUBSURF")
    sub.levels = subdiv
    sub.render_levels = subdiv
    select_only(obj)
    bpy.ops.object.modifier_apply(modifier="skin")
    bpy.ops.object.modifier_apply(modifier="sub")
    bpy.ops.object.shade_smooth()
    obj.select_set(False)
    return obj


def chain(name, points, radii, subdiv=2):
    edges = [(i, i + 1) for i in range(len(points) - 1)]
    return skin(name, points, edges, radii, 0, subdiv)


def ellipsoid(name, center, size, rot=None, segments=20, rings=12):
    """Scaled UV sphere: size = full extents (x, y, z) before rotation."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=0.5)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if rot is not None:
        bmesh.ops.rotate(bm, matrix=rot, verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(center), verts=bm.verts)
    obj = MS.mesh_obj(name, bm)
    select_only(obj)
    bpy.ops.object.shade_smooth()
    obj.select_set(False)
    return obj


def cone(name, base, tip, radius, segments=16, flat=1.0):
    """Ear: a cone from 'base' to 'tip', flattened across its width."""
    base, tip = Vector(base), Vector(tip)
    d = tip - base
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=radius, radius2=radius * 0.08, depth=d.length)
    bmesh.ops.scale(bm, vec=Vector((1.0, flat, 1.0)), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector((0, 0, d.length / 2)), verts=bm.verts)
    rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix()
    bmesh.ops.rotate(bm, matrix=rot, verts=bm.verts)
    bmesh.ops.translate(bm, vec=base, verts=bm.verts)
    obj = MS.mesh_obj(name, bm)
    select_only(obj)
    bpy.ops.object.shade_smooth()
    obj.select_set(False)
    return obj


def torus(name, center, major, minor, axis_rot, segs=28, ring=8):
    bm = bmesh.new()
    verts = []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        row = []
        for j in range(ring):
            b = 2 * math.pi * j / ring
            r = major + minor * math.cos(b)
            row.append(bm.verts.new((r * math.cos(a), r * math.sin(a), minor * math.sin(b))))
        verts.append(row)
    for i in range(segs):
        for j in range(ring):
            a, b = verts[i][j], verts[(i + 1) % segs][j]
            c, d = verts[(i + 1) % segs][(j + 1) % ring], verts[i][(j + 1) % ring]
            bm.faces.new((a, b, c, d))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.rotate(bm, matrix=axis_rot, verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(center), verts=bm.verts)
    obj = MS.mesh_obj(name, bm)
    select_only(obj)
    bpy.ops.object.shade_smooth()
    obj.select_set(False)
    return obj


def mirror_x(p):
    return (-p[0], p[1], p[2])


class Pet(MS.Builder):
    """Builder with pivot frames that only translate (the game turns the parts)."""

    def __init__(self, species):
        super().__init__({"id": species})
        self.species = species

    def part(self, name, origin=(0, 0, 0), axes=None):
        p = super().part(name, origin, axes)
        self.meta["pivot_" + name] = MS.to_unity(Vector(origin))
        return p


def legs(B, prefix_front, shoulder, front_pts, front_r, hip, hind_pts, hind_r, paw_r_front, paw_r_hind, paw2=True):
    """Four legs from one side's points (x > 0 is the animal's right), mirrored to the left."""
    for side, sx in (("r", 1), ("l", -1)):
        def sp(p):
            return (p[0] * sx, p[1], p[2])
        sh = sp(shoulder)
        B.part("leg_f" + side, sh)
        pts = [sp(p) for p in front_pts]
        B.add(chain("leg_f" + side, pts, front_r), "fur")
        paw = pts[-1]
        B.add(ellipsoid("paw_f" + side, (paw[0], paw[1] + paw_r_front * 0.35, paw[2]), (paw_r_front * 2, paw_r_front * 2.6, paw_r_front * 1.5)), "fur2" if paw2 else "fur")
        hp = sp(hip)
        B.part("leg_b" + side, hp)
        pts = [sp(p) for p in hind_pts]
        B.add(chain("leg_b" + side, pts, hind_r), "fur")
        paw = pts[-1]
        B.add(ellipsoid("paw_b" + side, (paw[0], paw[1] + paw_r_hind * 0.4, paw[2]), (paw_r_hind * 2, paw_r_hind * 2.8, paw_r_hind * 1.5)), "fur2" if paw2 else "fur")


def eyes(B, center_r, radius, look=(0, 1, 0)):
    for sx in (1, -1):
        c = Vector((center_r[0] * sx, center_r[1], center_r[2]))
        B.add(ellipsoid("eye", c, (radius * 2, radius * 1.7, radius * 2.1), segments=16, rings=10), "eye")
        # tiny catch light so the eyes look alive
        hl = c + Vector((0.3 * radius * sx, radius * 0.75, radius * 0.45))
        B.add(ellipsoid("eye_light", hl, (radius * 0.55, radius * 0.3, radius * 0.55), segments=8, rings=6), "fur2")


def collar(B, center, major, minor, tilt_deg):
    """Collar around the neck (ring normal along the neck) with its tag hanging in front."""
    rot = Matrix.Rotation(math.radians(-tilt_deg), 3, "X")
    B.add(torus("collar", center, major, minor, rot), "collar")
    n = rot @ Vector((0, 0, 1))
    down_front = Vector((0, 0.35, -1.0))
    d = (down_front - n * down_front.dot(n)).normalized()
    tag = Vector(center) + d * (major + minor * 0.6) + Vector((0, 0.006, -0.012))
    B.add(ellipsoid("tag", tag, (major * 0.38, 0.008, major * 0.42)), "tag")


# ======================================================================================= dog

def build_dog():
    B = Pet("dog")
    B.part("body", (0, 0, 0))
    B.add(chain("torso", [(0, -0.2, 0.34), (0, -0.04, 0.35), (0, 0.12, 0.36), (0, 0.2, 0.41), (0, 0.25, 0.47)],
                [(0.115, 0.11), (0.12, 0.116), (0.126, 0.122), (0.096, 0.094), (0.076, 0.074)]), "fur")
    B.add(ellipsoid("chest", (0, 0.19, 0.33), (0.14, 0.15, 0.17), Matrix.Rotation(math.radians(-25), 3, "X")), "fur2")
    collar(B, (0, 0.232, 0.45), 0.074, 0.011, 42)

    B.part("head", (0, 0.26, 0.48))
    B.add(chain("skull", [(0, 0.25, 0.56), (0, 0.31, 0.585), (0, 0.36, 0.565)], [(0.1, 0.095), (0.105, 0.1), (0.084, 0.08)]), "fur")
    B.add(chain("muzzle", [(0, 0.37, 0.53), (0, 0.44, 0.52), (0, 0.475, 0.517)], [(0.06, 0.054), (0.052, 0.047), (0.042, 0.038)]), "fur2")
    B.add(ellipsoid("nose", (0, 0.494, 0.532), (0.05, 0.036, 0.034)), "nose")
    B.add(ellipsoid("tongue", (0, 0.455, 0.474), (0.036, 0.055, 0.013), Matrix.Rotation(math.radians(-20), 3, "X")), "inner")
    eyes(B, (0.046, 0.388, 0.598), 0.018)
    for sx in (1, -1):
        rot = Matrix.Rotation(math.radians(-22 * sx), 3, "Y") @ Matrix.Rotation(math.radians(10), 3, "X")
        B.add(ellipsoid("ear", (0.105 * sx, 0.275, 0.53), (0.036, 0.088, 0.155), rot), "fur")

    B.part("tail", (0, -0.29, 0.38))
    B.add(chain("tail", [(0, -0.28, 0.38), (0, -0.35, 0.43), (0, -0.4, 0.5), (0, -0.42, 0.56), (0, -0.41, 0.6)],
                [0.036, 0.032, 0.026, 0.018, 0.011]), "fur")

    legs(B, "f", (0.07, 0.14, 0.32),
         [(0.07, 0.14, 0.36), (0.072, 0.15, 0.18), (0.072, 0.155, 0.06), (0.072, 0.17, 0.025)], [0.057, 0.043, 0.036, 0.033],
         (0.07, -0.19, 0.32),
         [(0.07, -0.19, 0.36), (0.078, -0.13, 0.2), (0.076, -0.2, 0.09), (0.076, -0.19, 0.025)], [0.076, 0.05, 0.036, 0.034],
         0.035, 0.036)
    return B


# ======================================================================================= cat

def build_cat():
    B = Pet("cat")
    B.part("body", (0, 0, 0))
    B.add(chain("torso", [(0, -0.13, 0.2), (0, -0.02, 0.205), (0, 0.08, 0.21), (0, 0.13, 0.24), (0, 0.16, 0.28)],
                [(0.07, 0.068), (0.076, 0.073), (0.071, 0.068), (0.055, 0.055), (0.045, 0.045)]), "fur")
    B.add(ellipsoid("bib", (0, 0.13, 0.21), (0.085, 0.08, 0.11), Matrix.Rotation(math.radians(-30), 3, "X")), "fur2")
    collar(B, (0, 0.148, 0.268), 0.043, 0.007, 40)

    B.part("head", (0, 0.165, 0.29))
    B.add(chain("skull", [(0, 0.16, 0.33), (0, 0.2, 0.34), (0, 0.228, 0.332)], [(0.07, 0.065), (0.073, 0.068), (0.056, 0.052)]), "fur")
    B.add(ellipsoid("cheeks", (0, 0.24, 0.312), (0.09, 0.052, 0.046)), "fur2")
    B.add(ellipsoid("nose", (0, 0.268, 0.327), (0.018, 0.011, 0.012)), "inner")
    eyes(B, (0.033, 0.246, 0.347), 0.016)
    for sx in (1, -1):
        base = (0.042 * sx, 0.175, 0.385)
        tip = (0.06 * sx, 0.18, 0.455)
        B.add(cone("ear", base, tip, 0.03, flat=0.45), "fur")
        B.add(cone("ear_in", (base[0] * 0.98, base[1] + 0.008, base[2] + 0.004), (tip[0] * 0.96, tip[1] + 0.007, tip[2] - 0.014), 0.019, flat=0.3), "inner")
        for k in range(3):
            a = (0.026 * sx, 0.262, 0.316 - k * 0.006)
            b = (0.1 * sx, 0.268 + k * 0.006, 0.322 - k * 0.018)
            B.add(MS.oriented_cylinder("whisker", a, b, 0.0012, segments=4), "fur2")

    B.part("tail", (0, -0.17, 0.22))
    B.add(chain("tail", [(0, -0.16, 0.22), (0, -0.25, 0.23), (0, -0.31, 0.28), (0, -0.33, 0.36), (0, -0.32, 0.43), (0, -0.29, 0.47)],
                [0.023, 0.022, 0.021, 0.02, 0.017, 0.012]), "fur")

    legs(B, "f", (0.04, 0.08, 0.19),
         [(0.04, 0.08, 0.21), (0.042, 0.09, 0.1), (0.042, 0.095, 0.035), (0.042, 0.105, 0.018)], [0.031, 0.022, 0.019, 0.02],
         (0.046, -0.12, 0.19),
         [(0.046, -0.12, 0.21), (0.05, -0.075, 0.12), (0.048, -0.14, 0.05), (0.048, -0.13, 0.018)], [0.043, 0.029, 0.02, 0.02],
         0.021, 0.022, paw2=True)
    return B


# ======================================================================================= rabbit

def build_rabbit():
    B = Pet("rabbit")
    B.part("body", (0, 0, 0))
    B.add(chain("torso", [(0, -0.08, 0.11), (0, 0.0, 0.12), (0, 0.06, 0.135), (0, 0.09, 0.16)],
                [(0.09, 0.085), (0.088, 0.085), (0.07, 0.068), (0.05, 0.05)]), "fur")
    B.add(ellipsoid("belly", (0, 0.06, 0.095), (0.095, 0.09, 0.085)), "fur2")

    B.part("head", (0, 0.09, 0.17))
    B.add(chain("skull", [(0, 0.09, 0.2), (0, 0.13, 0.205), (0, 0.16, 0.19)], [(0.056, 0.054), (0.054, 0.052), (0.04, 0.038)]), "fur")
    B.add(ellipsoid("muzzle", (0, 0.168, 0.176), (0.058, 0.042, 0.04)), "fur2")
    B.add(ellipsoid("nose", (0, 0.19, 0.185), (0.016, 0.009, 0.011)), "inner")
    eyes(B, (0.039, 0.142, 0.216), 0.014)
    for sx in (1, -1):
        rot = Matrix.Rotation(math.radians(-12), 3, "X") @ Matrix.Rotation(math.radians(10 * sx), 3, "Y")
        B.add(ellipsoid("ear", (0.024 * sx, 0.085, 0.31), (0.038, 0.017, 0.16), rot), "fur")
        B.add(ellipsoid("ear_in", (0.024 * sx, 0.092, 0.312), (0.024, 0.006, 0.13), rot), "inner")

    B.part("tail", (0, -0.16, 0.11))
    B.add(ellipsoid("pom", (0, -0.17, 0.11), (0.058, 0.052, 0.058)), "fur2")

    for side, sx in (("r", 1), ("l", -1)):
        B.part("leg_f" + side, (0.035 * sx, 0.07, 0.08))
        B.add(chain("leg_f" + side, [(0.035 * sx, 0.07, 0.09), (0.037 * sx, 0.095, 0.022)], [0.024, 0.018]), "fur")
        B.add(ellipsoid("paw_f", (0.037 * sx, 0.103, 0.012), (0.032, 0.046, 0.024)), "fur2")
        B.part("leg_b" + side, (0.06 * sx, -0.06, 0.07))
        B.add(ellipsoid("thigh", (0.066 * sx, -0.05, 0.072), (0.056, 0.12, 0.11)), "fur")
        B.add(ellipsoid("foot", (0.066 * sx, -0.005, 0.014), (0.042, 0.14, 0.028)), "fur2")
    return B


BUILDERS = {"dog": build_dog, "cat": build_cat, "rabbit": build_rabbit}


def main(argv):
    names = [a for a in argv if a in BUILDERS] or list(BUILDERS)
    preview = argv[argv.index("--preview") + 1] if "--preview" in argv else None
    os.makedirs(OUT_DIR, exist_ok=True)
    for name in names:
        MS.reset_scene()
        make_materials()
        B = BUILDERS[name]()
        path = os.path.join(OUT_DIR, name + ".bytes")
        stats = MS.export(B, path, lods=(None, 0.3))
        print(name, "LOD0 %d tris, LOD1 %d tris, %d KB" % (stats[0][1], stats[1][1], os.path.getsize(path) // 1024))
        if preview:
            B.s["bar_h"] = 0.9
            size = {"dog": 1.5, "cat": 1.0, "rabbit": 0.7}[name]
            MS.preview(preview.replace(".png", "_" + name + ".png"), B, res=(720, 540), samples=24,
                       target=(0, 0.05, size * 0.22), distance=size, lens=50)


if __name__ == "__main__":
    main(sys.argv[1:])
