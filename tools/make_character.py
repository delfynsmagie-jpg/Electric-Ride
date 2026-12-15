"""Builds the playable character of Electric Ride with Blender (bpy):

* body from the MakeHuman base mesh (CC0, via MPFB2) shaped as a young adult man,
* clothes cut from the base mesh's tights helper (t-shirt, jeans, sneakers), hair cap,
  eyes, a generated skin texture,
* the MPFB "game engine" skeleton (Unreal-style names) with MakeHuman's skin weights,
  posed in a T-pose so Unity's Humanoid avatar maps it cleanly,
* motion-capture animations from the CMU Graphics Lab database (free to use) retargeted
  onto that skeleton: idle, walk, run,
exported as one FBX for Unity.

Usage: venv/bin/python make_character.py <mpfb data dir> <cmu data dir> <out dir>
"""
import gzip
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

DATA, CMU, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
os.makedirs(OUT, exist_ok=True)
PREVIEW = "--preview" in sys.argv

# ------------------------------------------------------------------ base mesh

def load_obj(path):
    verts, uvs, faces = [], [], []
    group = None
    for line in open(path):
        if line.startswith("v "):
            verts.append([float(x) for x in line.split()[1:4]])
        elif line.startswith("vt "):
            uvs.append([float(x) for x in line.split()[1:3]])
        elif line.startswith("g "):
            group = line.split()[1]
        elif line.startswith("f "):
            corners = []
            for p in line.split()[1:]:
                parts = p.split("/")
                corners.append((int(parts[0]) - 1, int(parts[1]) - 1 if len(parts) > 1 and parts[1] else -1))
            faces.append((group, corners))
    return np.array(verts, dtype=np.float64), np.array(uvs, dtype=np.float64), faces


def load_target(name):
    path = os.path.join(DATA, "targets", "macrodetails", name + ".target.gz")
    out = []
    for line in gzip.open(path).read().decode().splitlines():
        p = line.split()
        if len(p) == 4:
            out.append((int(p[0]), float(p[1]), float(p[2]), float(p[3])))
    return out


V, UV, FACES = load_obj(os.path.join(DATA, "3dobjs", "base.obj"))
TARGETS = [
    ("caucasian-male-young", 0.34),
    ("african-male-young", 0.33),
    ("asian-male-young", 0.33),
    ("proportions/male-young-averagemuscle-averageweight-idealproportions", 0.8),
    ("universal-male-young-averagemuscle-maxweight", 0.05),
    ("universal-male-young-maxmuscle-averageweight", 0.25),
    ("height/male-young-averagemuscle-averageweight-maxheight", 0.06),
]
for name, w in TARGETS:
    for i, dx, dy, dz in load_target(name):
        V[i] += w * np.array([dx, dy, dz])


def to_blender(p):
    # MakeHuman: decimetres, Y up, Z forward -> Blender: metres, Z up, -Y forward
    return Vector((p[0] * 0.1, -p[2] * 0.1, p[1] * 0.1))


group_verts = {}
for g, corners in FACES:
    s = group_verts.setdefault(g, set())
    for vi, _ in corners:
        s.add(vi)


def joint(name):
    idx = sorted(group_verts["joint-" + name])
    return to_blender(V[idx].mean(axis=0))


ground = min(to_blender(V[i]).z for i in group_verts["body"])
LIFT = -ground  # feet on z = 0
print("height before lift: %.3f m" % (max(to_blender(V[i]).z for i in group_verts["body"]) - ground))


def P(i):
    v = to_blender(V[i])
    v.z += LIFT
    return v


def J(name):
    v = joint(name)
    v.z += LIFT
    return v

# ------------------------------------------------------------------ regions for clothes

SH_L, SH_R = J("l-shoulder"), J("r-shoulder")
EL_L, EL_R = J("l-elbow"), J("r-elbow")
NECK = J("neck")
WAIST_Z = J("spine-4").z + 0.02
ANK_L, ANK_R = J("l-ankle"), J("r-ankle")
HIP_Z = J("pelvis").z


def arm_t(p, left):
    sh, el = (SH_L, EL_L) if left else (SH_R, EL_R)
    d = el - sh
    return (p - sh).dot(d) / d.length_squared


def region(p, margin=0.0):
    """skin, shirt, pants or shoes for a point of the tights/body. A positive margin
    shrinks the clothed areas (used to keep skin under the edges of the clothes)."""
    left = p.x > 0
    sh = SH_L if left else SH_R
    on_arm = abs(p.x) > abs(sh.x) - 0.02 and p.z > HIP_Z
    if on_arm:
        upper = (EL_L - SH_L).length
        return "shirt" if arm_t(p, left) < 0.42 - margin / upper else "skin"
    if p.z > NECK.z - 0.035 - margin:
        return "skin"
    ank = ANK_L if left else ANK_R
    if p.z < ank.z + 0.05 - margin:
        return "shoes"
    if p.z < ank.z + 0.05 + margin:
        return "skin"
    if p.z < WAIST_Z:
        return "pants"
    return "shirt"

# ------------------------------------------------------------------ build meshes

def new_mesh(name, faces, offset=0.0):
    """faces: list of (corners). Keeps base-mesh vertex indices in a map for the weights."""
    used = sorted({vi for corners in faces for vi, _ in corners})
    remap = {vi: k for k, vi in enumerate(used)}
    coords = []
    normals_src = None
    for vi in used:
        coords.append(P(vi))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(c) for c in coords], [], [[remap[vi] for vi, _ in corners] for corners in faces])
    uv_layer = mesh.uv_layers.new(name="UVMap")
    li = 0
    for corners in faces:
        for vi, ti in corners:
            uv_layer.data[li].uv = UV[ti] if ti >= 0 else (0.0, 0.0)
            li += 1
    mesh.update()
    if offset != 0.0:
        mesh.calc_normals_split() if hasattr(mesh, "calc_normals_split") else None
        for v in mesh.vertices:
            v.co += v.normal * offset
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj["base_indices"] = used
    return obj


bpy.ops.wm.read_factory_settings(use_empty=True)

body_faces, shirt_faces, pants_faces, shoe_faces = [], [], [], []
for g, corners in FACES:
    if g == "body":
        regs = [region(P(vi), 0.03) for vi, _ in corners]
        # skin stays where any corner is skin, so no hole opens at the cuffs and collar
        if all(r != "skin" for r in regs) and all(r == regs[0] for r in regs) and regs[0] in ("shirt", "pants"):
            continue
        if all(r == "shoes" for r in regs):
            continue
        body_faces.append(corners)
    elif g == "helper-tights":
        regs = [region(P(vi)) for vi, _ in corners]
        if any(r == "skin" for r in regs):
            continue
        r = max(set(regs), key=regs.count)
        (shirt_faces if r == "shirt" else pants_faces if r == "pants" else shoe_faces).append(corners)

body = new_mesh("Body", body_faces)
shirt = new_mesh("Shirt", shirt_faces, 0.007)
pants = new_mesh("Pants", pants_faces, 0.006)
shoes = new_mesh("Shoes", shoe_faces, 0.014)
EYE_Z = J("l-eye").z
EYE_Y = J("l-eye").y


def short_hair(corners):
    """Keeps the scalp part of the long-hair helper: a short haircut."""
    for vi, _ in corners:
        p = P(vi)
        front = p.y < EYE_Y + 0.03
        if front and p.z < EYE_Z + 0.045:
            return False
        if not front and p.z < EYE_Z - 0.035:
            return False
    return True


def scalp(corners):
    """Body faces covered by a short haircut (above the hairline, around the head)."""
    for vi, _ in corners:
        p = P(vi)
        rel = p - Vector((0, EYE_Y, EYE_Z))
        if p.z < NECK.z + 0.03:
            return False
        front = rel.y < 0.035
        if front and rel.z < 0.05:
            return False
        if not front and rel.z < -0.01 and abs(p.x) > 0.055:
            return False  # around the ears
        if not front and rel.z < -0.055:
            return False  # nape
    return True


hair = new_mesh("Hair", [c for g, c in FACES if g == "body" and scalp(c)], 0.007)
eyes = new_mesh("Eyes", [c for g, c in FACES if g in ("helper-l-eye", "helper-r-eye")])
# the eyes share the body UV atlas: stretch each eye's island to the whole eye texture
eye_islands = []
for g in ("helper-l-eye", "helper-r-eye"):
    us = [UV[ti] for gg, cs in FACES if gg == g for _, ti in cs]
    us = np.array(us)
    eye_islands.append((us.min(axis=0), us.max(axis=0)))
uvl = eyes.data.uv_layers[0]
for poly in eyes.data.polygons:
    for li in poly.loop_indices:
        uv = Vector(uvl.data[li].uv)
        for lo, hi in eye_islands:
            if lo[0] - 1e-6 <= uv.x <= hi[0] + 1e-6 and lo[1] - 1e-6 <= uv.y <= hi[1] + 1e-6:
                uvl.data[li].uv = ((uv.x - lo[0]) / (hi[0] - lo[0]), (uv.y - lo[1]) / (hi[1] - lo[1]))
                break
# where each pupil is in that normalised space (most forward vertex of each eye)
pupils = []
for k, g in enumerate(("helper-l-eye", "helper-r-eye")):
    best, fuv = 1e9, (0.5, 0.5)
    lo, hi = eye_islands[k]
    for gg, cs in FACES:
        if gg != g:
            continue
        for vi, ti in cs:
            if P(vi).y < best:
                best = P(vi).y
                fuv = ((UV[ti][0] - lo[0]) / (hi[0] - lo[0]), (UV[ti][1] - lo[1]) / (hi[1] - lo[1]))
    pupils.append(fuv)
print("pupils uv", pupils)
# material index 1 for the right eye
eye_face_groups = [g for g, c in FACES if g in ("helper-l-eye", "helper-r-eye")]
for poly, g in zip(eyes.data.polygons, eye_face_groups):
    poly.material_index = 0 if g == "helper-l-eye" else 1
print("faces: body %d shirt %d pants %d shoes %d" % (len(body_faces), len(shirt_faces), len(pants_faces), len(shoe_faces)))

# ------------------------------------------------------------------ materials and skin texture

def image_from_array(name, arr):
    h, w = arr.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=True)
    rgba = np.ones((h, w, 4), dtype=np.float32)
    rgba[..., :3] = arr[..., :3]
    img.pixels.foreach_set(rgba[::-1].ravel())  # Blender images start at the bottom row
    img.filepath_raw = os.path.join(OUT, name + ".png")
    img.file_format = "PNG"
    img.save()
    return img


def mask(name, size):
    from PIL import Image
    im = Image.open(os.path.join(DATA, "textures", name)).convert("L").resize((size, size))
    return np.asarray(im, dtype=np.float32) / 255.0


def skin_texture(size=1024):
    rng = np.random.default_rng(3)
    base = np.array([0.80, 0.60, 0.48], dtype=np.float32)
    noise = rng.normal(0, 1, (size // 8, size // 8)).astype(np.float32)
    from PIL import Image
    n = np.asarray(Image.fromarray(noise).resize((size, size), Image.BICUBIC), dtype=np.float32)
    tex = np.ones((size, size, 3), dtype=np.float32) * base
    tex *= (1.0 + 0.025 * n)[..., None]
    lips = mask("mpfb_lips.jpg", size)[..., None]
    ears = mask("mpfb_ears.jpg", size)[..., None]
    lids = mask("mpfb_eyelids.jpg", size)[..., None]
    nails = (mask("mpfb_fingernails.jpg", size) + mask("mpfb_toenails.jpg", size))[..., None]
    tex = tex * (1 - lips * 0.85) + np.array([0.62, 0.32, 0.3]) * lips * 0.85
    tex = tex * (1 - ears * 0.3) + np.array([0.82, 0.52, 0.44]) * ears * 0.3
    tex = tex * (1 - lids * 0.4) + np.array([0.6, 0.42, 0.36]) * lids * 0.4
    tex = tex * (1 - nails * 0.6) + np.array([0.9, 0.75, 0.7]) * nails * 0.6
    return np.clip(tex, 0, 1)


def eyebrows_into(tex, size):
    """Paints eyebrows on the face, found from the brow-ridge vertices of the mesh."""
    from PIL import Image, ImageDraw, ImageFilter
    img = Image.fromarray((tex * 255).astype(np.uint8))
    layer = Image.new("L", img.size, 0)
    d = ImageDraw.Draw(layer)
    eye_l, eye_r = J("l-eye"), J("r-eye")
    for eye in (eye_l, eye_r):
        pts = []
        for g, corners in FACES:
            if g != "body":
                continue
            for vi, ti in corners:
                p = P(vi)
                rel = p - eye
                if 0.017 < rel.z < 0.027 and abs(rel.x) < 0.026 and rel.y < -0.008:
                    pts.append((rel.x, UV[ti]))
        if len(pts) < 4:
            continue
        xs = np.array([t[0] for t in pts])
        us = np.array([t[1] for t in pts])
        bins = np.linspace(xs.min(), xs.max(), 7)
        line = []
        for k in range(len(bins) - 1):
            sel = (xs >= bins[k]) & (xs <= bins[k + 1])
            if sel.any():
                u, v = us[sel].mean(axis=0)
                line.append((u * size, (1 - v) * size))
        if len(line) >= 2:
            d.line(line, fill=210, width=max(3, size // 180), joint="curve")
    layer = layer.filter(ImageFilter.GaussianBlur(size / 700))
    a = np.asarray(layer, dtype=np.float32)[..., None] / 255.0
    brow = np.array([0.18, 0.11, 0.07])
    return tex * (1 - a * 0.85) + brow * a * 0.85


def make_material(name, color, rough=0.6, image=None, metallic=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metallic
    if image is not None:
        tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = image
        mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def denim(size=512):
    rng = np.random.default_rng(5)
    base = np.array([0.16, 0.24, 0.42])
    n = rng.normal(0, 1, (size, size)).astype(np.float32)
    diag = (np.add.outer(np.arange(size), np.arange(size)) % 4 < 2).astype(np.float32)
    t = base * (1 + 0.08 * n[..., None] + 0.06 * diag[..., None])
    return np.clip(t, 0, 1)


def iris(front_uv, size=256):
    """Brown iris and pupil around the front of the eye, white sclera elsewhere."""
    from PIL import Image, ImageDraw, ImageFilter
    img = Image.new("RGB", (size, size), (228, 224, 220))
    d = ImageDraw.Draw(img)
    cx, cy = front_uv[0] * size, (1 - front_uv[1]) * size
    r = size * 0.2
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(78, 50, 30))
    d.ellipse([cx - r * 0.75, cy - r * 0.75, cx + r * 0.75, cy + r * 0.75], fill=(108, 72, 42))
    d.ellipse([cx - r * 0.38, cy - r * 0.38, cx + r * 0.38, cy + r * 0.38], fill=(10, 8, 8))
    d.ellipse([cx + r * 0.2, cy - r * 0.45, cx + r * 0.38, cy - r * 0.27], fill=(250, 250, 250))
    img = img.filter(ImageFilter.GaussianBlur(size / 256))
    return np.asarray(img, dtype=np.float32) / 255.0


def paint_regions(tex, size):
    """Paints, in the skin atlas, the scalp in hair colour and the skin just under the
    clothing edges in the clothing colour, so the cuts never show as jagged holes."""
    from PIL import Image, ImageDraw, ImageFilter
    layers = {k: Image.new("L", (size, size), 0) for k in ("hair", "shirt", "pants")}
    draws = {k: ImageDraw.Draw(v) for k, v in layers.items()}
    for g, corners in FACES:
        if g != "body":
            continue
        poly = [(UV[ti][0] * size, (1 - UV[ti][1]) * size) for _, ti in corners]
        pts = [P(vi) for vi, _ in corners]
        if all(scalp_soft(p) for p in pts):
            draws["hair"].polygon(poly, fill=255)
            continue
        regs = [region(p, -0.03) for p in pts]
        if all(r == "shirt" for r in regs):
            draws["shirt"].polygon(poly, fill=255)
        elif all(r in ("pants", "shoes") for r in regs):
            draws["pants"].polygon(poly, fill=255)
    out = tex.copy()
    colors = {"hair": np.array([0.07, 0.05, 0.035]), "shirt": np.array([0.08, 0.09, 0.1]), "pants": np.array([0.16, 0.24, 0.42])}
    for k, layer in layers.items():
        a = np.asarray(layer.filter(ImageFilter.GaussianBlur(1.2 if k != "hair" else 2.0)), dtype=np.float32)[..., None] / 255.0
        out = out * (1 - a) + colors[k] * a
    return out


def scalp_soft(p):
    rel = p - Vector((0, EYE_Y, EYE_Z))
    if p.z < NECK.z + 0.02:
        return False
    front = rel.y < 0.035
    if front:
        return rel.z > 0.042
    return rel.z > (-0.02 if abs(p.x) > 0.055 else -0.065)


skin_arr = paint_regions(eyebrows_into(skin_texture(1024), 1024), 1024)
skin_img = image_from_array("rider_skin", skin_arr)
mat_skin = make_material("Skin", (1, 1, 1), 0.55, skin_img)
mat_shirt = make_material("Shirt", (0.08, 0.09, 0.1), 0.85)
mat_pants = make_material("Jeans", (1, 1, 1), 0.9, image_from_array("rider_denim", denim()))
mat_shoes = make_material("Sneakers", (0.92, 0.92, 0.9), 0.6)
mat_hair = make_material("Hair", (0.06, 0.04, 0.03), 0.7)
mat_eyes = make_material("EyeL", (1, 1, 1), 0.15, image_from_array("rider_eye_l", iris(pupils[0])))
mat_eyes_r = make_material("EyeR", (1, 1, 1), 0.15, image_from_array("rider_eye_r", iris(pupils[1])))
eyes.data.materials.append(mat_eyes)
eyes.data.materials.append(mat_eyes_r)
for obj, mat in ((body, mat_skin), (shirt, mat_shirt), (pants, mat_pants), (shoes, mat_shoes), (hair, mat_hair)):
    obj.data.materials.append(mat)
# dark rubber soles
mat_sole = make_material("Sole", (0.12, 0.12, 0.13), 0.8)
shoes.data.materials.append(mat_sole)
for poly in shoes.data.polygons:
    if all(shoes.data.vertices[v].co.z < 0.025 for v in poly.vertices):
        poly.material_index = 1

# ------------------------------------------------------------------ skeleton

rig = json.load(open(os.path.join(DATA, "rigs", "standard", "rig.game_engine.json")))
weights = json.load(open(os.path.join(DATA, "rigs", "standard", "weights.game_engine.json")))["weights"]


def bone_point(spec):
    st = spec.get("strategy")
    if st == "CUBE":
        return J(spec["cube_name"][len("joint-"):])
    if st in ("MEAN", "VERTEX"):
        idx = spec.get("vertex_indices") or [spec.get("vertex_index")]
        acc = Vector((0, 0, 0))
        for i in idx:
            acc += P(i)
        return acc / len(idx)
    d = spec["default_position"]
    return Vector((d[0], d[1], d[2] + LIFT))


arm_data = bpy.data.armatures.new("RiderRig")
arm = bpy.data.objects.new("Rider", arm_data)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
ebones = {}
for name, spec in rig.items():
    if name == "Root":
        continue
    eb = arm_data.edit_bones.new(name)
    eb.head = bone_point(spec["head"])
    eb.tail = bone_point(spec["tail"])
    if (eb.tail - eb.head).length < 1e-4:
        eb.tail = eb.head + Vector((0, 0, 0.05))
    eb.roll = spec.get("roll", 0.0)
    ebones[name] = eb
for name, spec in rig.items():
    if name == "Root":
        continue
    parent = spec.get("parent")
    if parent and parent in ebones:
        ebones[name].parent = ebones[parent]
bpy.ops.object.mode_set(mode="OBJECT")

meshes = [body, shirt, pants, shoes, hair, eyes]
for obj in meshes:
    used = list(obj["base_indices"])
    lookup = {vi: k for k, vi in enumerate(used)}
    for bone, entries in weights.items():
        if bone == "Root" or not entries:
            continue
        vg = None
        for vi, w in entries:
            k = lookup.get(vi)
            if k is None:
                continue
            if vg is None:
                vg = obj.vertex_groups.new(name=bone)
            vg.add([k], w, "REPLACE")
    obj.parent = arm
    mod = obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm

# ------------------------------------------------------------------ T-pose (arms horizontal, palms down)

def align_bone(pb, direction):
    """Rotates a pose bone (in armature space) so its head->tail points along direction."""
    bpy.context.view_layer.update()
    cur = (pb.tail - pb.head).normalized()
    q = cur.rotation_difference(direction.normalized())
    m = pb.matrix.copy()
    loc = m.to_translation()
    rot = q.to_matrix().to_4x4() @ m.to_3x3().to_4x4()
    rot.translation = loc
    pb.matrix = rot
    bpy.context.view_layer.update()


bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="POSE")
for side, sx in (("l", 1.0), ("r", -1.0)):
    for b in ("upperarm_", "lowerarm_", "hand_"):
        align_bone(arm.pose.bones[b + side], Vector((sx, 0, 0)))
    for b in ("thigh_", "calf_"):
        align_bone(arm.pose.bones[b + side], Vector((0, 0, -1)))
bpy.ops.object.mode_set(mode="OBJECT")
for obj in meshes:
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier="Armature")
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="POSE")
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode="OBJECT")
for obj in meshes:
    mod = obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm

rest = {b.name: b.matrix_local.copy() for b in arm.data.bones}
hips_height = rest["pelvis"].translation.z
print("hips height %.3f m" % hips_height)
json.dump({"hips_height": hips_height, "height": max(v.co.z for v in body.data.vertices)}, open(os.path.join(OUT, "rider_info.json"), "w"))

# ------------------------------------------------------------------ motion capture retargeting

MAP = {
    "pelvis": "Hips", "spine_01": "LowerBack", "spine_02": "Spine", "spine_03": "Spine1",
    "neck_01": "Neck", "head": "Head",
    "clavicle_l": "LeftShoulder", "upperarm_l": "LeftArm", "lowerarm_l": "LeftForeArm", "hand_l": "LeftHand",
    "clavicle_r": "RightShoulder", "upperarm_r": "RightArm", "lowerarm_r": "RightForeArm", "hand_r": "RightHand",
    "thigh_l": "LeftUpLeg", "calf_l": "LeftLeg", "foot_l": "LeftFoot", "ball_l": "LeftToeBase",
    "thigh_r": "RightUpLeg", "calf_r": "RightLeg", "foot_r": "RightFoot", "ball_r": "RightToeBase",
}
ORDER = [b.name for b in arm.data.bones]  # parents come before children


def import_bvh(path):
    before = set(bpy.data.objects)
    bpy.ops.import_anim.bvh(filepath=path, rotate_mode="NATIVE", axis_forward="-Z", axis_up="Y",
                            global_scale=0.056444, use_fps_scale=False, update_scene_fps=False, update_scene_duration=False)
    src = [o for o in bpy.data.objects if o not in before][0]
    return src


def bone_dir_world(obj, name, rest_space=True):
    """Rest direction of a source bone: towards its children when it has some (zero-length
    BVH joints such as the hands get a meaningful direction this way)."""
    b = obj.data.bones[name]
    m = obj.matrix_world @ b.matrix_local
    head = m.translation
    kids = [obj.matrix_world @ c.head_local for c in b.children]
    kids = [k for k in kids if (k - head).length > 1e-3]
    if kids:
        target = sum(kids, Vector((0, 0, 0))) / len(kids)
        return (target - head).normalized()
    return (m @ Vector((0, max(b.length, 1e-3), 0)) - head).normalized()


def retarget(bvh_file, action_name, start, end, step, in_place=True, heading="average"):
    """heading: "average" turns the whole clip so the actor faces the character's forward on
    average; "lock" removes every turn of the hips (a dive without the actor's twist)."""
    src = import_bvh(os.path.join(CMU, bvh_file))
    sw = src.matrix_world
    # reference pose of the source: its rest pose with every limb swung onto our T-pose directions
    ref = {}
    for tname, sname in MAP.items():
        sb = src.data.bones[sname]
        srest = (sw @ sb.matrix_local).to_quaternion()
        sdir = bone_dir_world(src, sname)
        tb = arm.data.bones[tname]
        tdir = ((arm.matrix_world @ tb.matrix_local) @ Vector((0, tb.length, 0)) - (arm.matrix_world @ tb.matrix_local).translation).normalized()
        swing = sdir.rotation_difference(tdir) if tname not in ("pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "head") else Quaternion()
        ref[tname] = swing @ srest
    s_leg = (sw @ src.data.bones["LeftUpLeg"].matrix_local).translation.z - (sw @ src.data.bones["LeftFoot"].matrix_local).translation.z
    t_leg = rest["thigh_l"].translation.z - rest["foot_l"].translation.z
    scale = t_leg / max(1e-4, s_leg)
    # hips height of the source standing straight, estimated with our proportions
    s_stand = rest["pelvis"].translation.z / scale

    action = bpy.data.actions.new(action_name)
    arm.animation_data_create()
    arm.animation_data.action = action
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"

    frames = list(range(start, end + 1, step))
    hips_track = []
    scene = bpy.context.scene
    for f in frames:
        scene.frame_set(f)
        hips_track.append((sw @ src.pose.bones["Hips"].matrix).translation.copy())
    # heading of the actor (left hip minus right hip, 0 = the character's rest facing)
    yaws = []
    for f in frames:
        scene.frame_set(f)
        side = (sw @ src.pose.bones["LeftUpLeg"].matrix).translation - (sw @ src.pose.bones["RightUpLeg"].matrix).translation
        yaws.append(math.atan2(side.y, side.x))
    if heading == "average":
        mean = math.atan2(sum(math.sin(y) for y in yaws), sum(math.cos(y) for y in yaws))
        yaws = [mean] * len(yaws)
    else:
        # unwrap so the correction never jumps by a full turn
        for k in range(1, len(yaws)):
            while yaws[k] - yaws[k - 1] > math.pi:
                yaws[k] -= 2 * math.pi
            while yaws[k] - yaws[k - 1] < -math.pi:
                yaws[k] += 2 * math.pi
    # remove the travel: straight line from first to last frame (keeps bob and sway)
    first, last = hips_track[0], hips_track[-1]
    for k, f in enumerate(frames):
        scene.frame_set(f)
        face = Quaternion((0, 0, 1), -yaws[k])
        world = {}
        for tname in ORDER:
            if tname in MAP:
                sq = face @ (sw @ src.pose.bones[MAP[tname]].matrix).to_quaternion()
                delta = sq @ ref[tname].inverted()
                world[tname] = delta @ rest[tname].to_quaternion()
        # convert world rotations into pose-bone basis, parents first
        pose_world = {}
        for tname in ORDER:
            bone = arm.data.bones[tname]
            pb = arm.pose.bones[tname]
            parent = bone.parent
            local_rest = (parent.matrix_local.inverted() @ bone.matrix_local) if parent else bone.matrix_local.copy()
            parent_world = pose_world[parent.name] if parent else Matrix.Identity(4)
            if tname in world:
                desired = world[tname].to_matrix().to_4x4()
                desired.translation = (parent_world @ local_rest).translation
                if tname == "pelvis":
                    h = hips_track[k]
                    t = k / max(1, len(frames) - 1)
                    travel = first.lerp(last, t) if in_place else first
                    off = face @ ((h - travel) * scale)
                    desired.translation = rest["pelvis"].translation + Vector((off.x, off.y, (h.z - s_stand) * scale))
                basis = (parent_world @ local_rest).inverted() @ desired
            else:
                basis = Matrix.Identity(4)
            pb.matrix_basis = basis
            pose_world[tname] = parent_world @ local_rest @ basis
            fr = k + 1
            pb.keyframe_insert("rotation_quaternion", frame=fr, group=tname)
            if tname == "pelvis":
                pb.keyframe_insert("location", frame=fr, group=tname)
    action.use_fake_user = True
    bpy.data.objects.remove(src, do_unlink=True)
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    print("retargeted %s: %d frames" % (action_name, len(frames)))
    return action


CLIPS = [
    # file, name, first frame, last frame (120 fps source, sampled every 4 frames = 30 fps)
    ("111/111_28.bvh", "Idle", 120, 840),
    ("007/07_01.bvh", "Walk", 40, 172),
    ("009/09_01.bvh", "Run", 20, 108),
    # crash: thrown forward, landing face down (90_16 "fall on face")
    ("090/90_16.bvh", "Fall", 348, 520),
    # getting up from lying face down (111_06 "get up from floor", second half)
    ("111/111_06.bvh", "GetUp", 800, 1300),
]
scene = bpy.context.scene
scene.render.fps = 30
actions = []
for f, name, a, b in CLIPS:
    actions.append(retarget(f, name, a, b, 4, in_place=True, heading="lock" if name == "Fall" else "average"))

# ------------------------------------------------------------------ export

for obj in bpy.context.scene.objects:
    obj.select_set(obj == arm or obj in meshes)
bpy.context.view_layer.objects.active = arm
arm.animation_data.action = actions[0]
fbx = os.path.join(OUT, "Rider.fbx")
bpy.ops.export_scene.fbx(
    filepath=fbx, use_selection=True, object_types={"ARMATURE", "MESH"},
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
    add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.5,
    path_mode="COPY", embed_textures=False, mesh_smooth_type="FACE", use_armature_deform_only=True)
print("exported", fbx, os.path.getsize(fbx))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "rider.blend"))
