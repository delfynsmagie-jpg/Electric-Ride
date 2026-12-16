"""Builds the playable character of Electric Ride with Blender (bpy):

* body from the MakeHuman base mesh (CC0, via MPFB2) shaped as a young adult man,
* clothes cut from the base mesh's tights helper (t-shirt, jeans, sneakers), hair cap,
  eyes, a generated skin texture,
* the MPFB "game engine" skeleton (Unreal-style names) with MakeHuman's skin weights,
  posed in a T-pose so Unity's Humanoid avatar maps it cleanly,
* motion-capture animations from the CMU Graphics Lab database (free to use) retargeted
  onto that skeleton: idle, walk, run,
exported as one FBX for Unity.

Usage: venv/bin/python make_character.py <mpfb data dir> <cmu data dir> <out dir> [--female]
Without --female: Rider.fbx (young man). With it: RiderF.fbx (young woman), same skeleton
and clip names, so the same Animator controller drives both.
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
FEMALE = "--female" in sys.argv
# roll added to the arm bones (upper arm, forearm, hand; degrees): the CMU actors carry their
# upper arms turned in by about 45 degrees, which the skin cannot follow at the shoulder
ARM_TWIST = [float(x) for x in os.environ.get("ARM_TWIST", "45,0,0").split(",")]
NAME = "RiderF" if FEMALE else "Rider"
TEXP = "riderf" if FEMALE else "rider"   # prefix of the exported textures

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
    ("caucasian-female-young", 0.34),
    ("african-female-young", 0.33),
    ("asian-female-young", 0.33),
    ("proportions/female-young-averagemuscle-averageweight-idealproportions", 0.85),
    ("universal-female-young-maxmuscle-averageweight", 0.12),
    ("height/female-young-averagemuscle-averageweight-maxheight", 0.12),
] if FEMALE else [
    ("caucasian-male-young", 0.34),
    ("african-male-young", 0.33),
    ("asian-male-young", 0.33),
    ("proportions/male-young-averagemuscle-averageweight-idealproportions", 0.8),
    ("universal-male-young-averagemuscle-maxweight", 0.05),
    ("universal-male-young-maxmuscle-averageweight", 0.3),
    ("height/male-young-averagemuscle-averageweight-maxheight", 0.08),
]
for name, w in TARGETS:
    for i, dx, dy, dz in load_target(name):
        V[i] += w * np.array([dx, dy, dz])

# ------------------------------------------------------------------ face (MakeHuman detail targets, CC0)
# A friendly, natural face: eyes a little more open, a light smile in the corners of the
# mouth, relaxed brows. The targets come from the MakeHuman repository (makehuman/data);
# set MH_DATA to its folder. Without it the plain macro face is kept.
MH_DATA = os.environ.get("MH_DATA", "/tmp/mh/makehuman/makehuman/data")


def load_target_file(path):
    out = []
    opener = gzip.open if path.endswith(".gz") else open
    with opener(path, "rt") as f:
        for line in f:
            if line.startswith("#"):
                continue
            p = line.split()
            if len(p) == 4:
                out.append((int(p[0]), float(p[1]), float(p[2]), float(p[3])))
    return out


FACE_COMMON = [
    ("expression/units/caucasian/mouth-corner-puller", 0.32),
    ("expression/units/caucasian/eye-left-opened-up", 0.35),
    ("expression/units/caucasian/eye-right-opened-up", 0.35),
    ("eyes/l-eye-height2-incr", 0.35),
    ("eyes/r-eye-height2-incr", 0.35),
    ("eyes/l-eye-bag-decr", 0.5),
    ("eyes/r-eye-bag-decr", 0.5),
    ("eyebrows/eyebrows-angle-up", 0.25),
    ("mouth/mouth-angles-up", 0.35),
]
FACE = FACE_COMMON + ([
    ("nose/nose-scale-horiz-decr", 0.25),
    ("nose/nose-point-width-decr", 0.3),
    ("mouth/mouth-upperlip-volume-incr", 0.25),
    ("mouth/mouth-lowerlip-volume-incr", 0.3),
    ("chin/chin-width-decr", 0.3),
    ("cheek/l-cheek-bones-incr", 0.3),
    ("cheek/r-cheek-bones-incr", 0.3),
    ("eyes/l-eye-scale-incr", 0.2),
    ("eyes/r-eye-scale-incr", 0.2),
] if FEMALE else [
    ("chin/chin-width-incr", 0.25),
    ("cheek/l-cheek-bones-incr", 0.2),
    ("cheek/r-cheek-bones-incr", 0.2),
    ("eyebrows/eyebrows-trans-down", 0.15),
])
if os.environ.get("FACE_EXTRA"):
    # quick tuning: FACE_EXTRA="target:weight,target:weight"
    for item in os.environ["FACE_EXTRA"].split(","):
        n, w = item.rsplit(":", 1)
        FACE.append((n, float(w)))
if os.path.isdir(os.path.join(MH_DATA, "targets")):
    for name, w in FACE:
        path = os.path.join(MH_DATA, "targets", name + ".target")
        if not os.path.exists(path):
            print("face target missing:", name)
            continue
        for i, dx, dy, dz in load_target_file(path):
            V[i] += w * np.array([dx, dy, dz])
else:
    print("MH_DATA not found: plain face")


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
WR_L, WR_R = J("l-hand"), J("r-hand")
TIP_L, TIP_R = J("l-finger-3-4"), J("r-finger-3-4")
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
    el = EL_L if left else EL_R
    wr = WR_L if left else WR_R
    # near the arm itself: shoulder -> elbow -> wrist -> hand (wide hips are not arms)
    def seg_dist(a, b):
        d = b - a
        t = max(0.0, min(1.0, (p - a).dot(d) / d.length_squared))
        return (p - (a + d * t)).length, t
    d1, t1 = seg_dist(sh, el)
    d2, _ = seg_dist(el, wr)
    d3, _ = seg_dist(wr, TIP_L if left else TIP_R)
    fore = (wr - el).normalized()
    in_hand = (p - wr).length < 0.13 and (p - wr).dot(fore) > -0.01
    on_arm = (t1 > 0.05 and d1 < 0.075) or d2 < 0.07 or d3 < 0.06 or in_hand
    if on_arm:
        upper = (EL_L - SH_L).length
        return "shirt" if arm_t(p, left) < 0.42 - margin / upper else "skin"
    if p.z > NECK.z - 0.035 - margin and math.hypot(p.x - NECK.x, p.y - NECK.y) < 0.085:
        return "skin"
    if p.z > NECK.z + 0.03:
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
        # the T-shirt hangs a few centimetres over the waistband (no gap when bending)
        if r == "pants" and all(P(vi).z > WAIST_Z - 0.045 for vi, _ in corners):
            shirt_faces.append(corners)

body = new_mesh("Body", body_faces)
shirt = new_mesh("Shirt", shirt_faces, 0.0095)
pants = new_mesh("Pants", pants_faces, 0.006)
shoes = new_mesh("Shoes", shoe_faces, 0.014)


def fit_to_body(obj, gap_fn, report):
    """Pulls a garment towards the skin: every vertex further than its allowed gap from the
    body surface is brought back to that gap (MakeHuman's tights helper stands well off the
    shoulders, which made the T-shirt look padded)."""
    from mathutils.bvhtree import BVHTree
    verts, polys, index = [], [], {}
    for g, corners in FACES:
        if g != "body":
            continue
        ids = []
        for vi, _ in corners:
            if vi not in index:
                index[vi] = len(verts)
                verts.append(P(vi))
            ids.append(index[vi])
        polys.append(ids)
    bvh = BVHTree.FromPolygons(verts, polys)
    moved, worst = 0, 0.0
    for v in obj.data.vertices:
        loc, nrm, _, dist = bvh.find_nearest(v.co)
        if loc is None:
            continue
        gap = gap_fn(v.co)
        worst = max(worst, dist)
        if dist > gap:
            v.co = loc + (v.co - loc).normalized() * gap
            moved += 1
    obj.data.update()
    print("%s fitted: %d vertices pulled in (largest gap was %.1f mm)" % (report, moved, worst * 1000))


SHOULDER_Z = J("l-shoulder").z


def shirt_gap(p):
    # close on the shoulders and the sleeves, a little looser on the chest and the belly
    if p.z > SHOULDER_Z - 0.06 or abs(p.x) > 0.17:
        return 0.0065
    return 0.0115


fit_to_body(shirt, shirt_gap, "shirt")
fit_to_body(pants, lambda p: 0.008, "jeans")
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
        if not front and rel.z < 0.012 and abs(p.x) > 0.058:
            return False  # around and above the ears (the painted scalp shows there)
        if not front and rel.z < -0.055:
            return False  # nape
    return True


hair = new_mesh("Hair", [c for g, c in FACES if g == "body" and scalp(c)], 0.007)
# hair styles, chosen in the game: short (above), shaved close to the scalp, long to the shoulders
hair_buzz = new_mesh("HairBuzz", [c for g, c in FACES if g == "body" and scalp(c)], 0.0025)
EYE_PROXY = os.path.join(MH_DATA, "eyes", "high-poly")


def fit_proxy(folder, name):
    """Loads a MakeHuman proxy (.mhclo + .obj) and fits it to the shaped base mesh."""
    mhclo = [f for f in os.listdir(folder) if f.endswith(".mhclo")][0]
    scales, refs, objf, in_verts = {}, [], None, False
    for line in open(os.path.join(folder, mhclo)):
        p = line.split()
        if not p or p[0].startswith("#"):
            continue
        if p[0] in ("x_scale", "y_scale", "z_scale"):
            scales[p[0][0]] = (int(p[1]), int(p[2]), float(p[3]))
        elif p[0] == "obj_file":
            objf = p[1]
        elif p[0] == "verts":
            in_verts = True
        elif in_verts and len(p) == 9:
            refs.append(([int(x) for x in p[0:3]], [float(x) for x in p[3:6]], [float(x) for x in p[6:9]]))
        elif in_verts and len(p) == 1 and p[0].isdigit():
            refs.append(([int(p[0])] * 3, [1.0, 0.0, 0.0], [0.0, 0.0, 0.0]))
        else:
            in_verts = False
    axis = {"x": 0, "y": 1, "z": 2}
    sc = [abs(V[scales[k][0]][axis[k]] - V[scales[k][1]][axis[k]]) / scales[k][2] for k in ("x", "y", "z")]
    pts = []
    for idx, w, d in refs:
        q = w[0] * V[idx[0]] + w[1] * V[idx[1]] + w[2] * V[idx[2]] + np.array([d[0] * sc[0], d[1] * sc[1], d[2] * sc[2]])
        v = to_blender(q)
        v.z += LIFT
        pts.append(v)
    uvs, faces = [], []
    for line in open(os.path.join(folder, objf)):
        if line.startswith("vt "):
            uvs.append([float(x) for x in line.split()[1:3]])
        elif line.startswith("f "):
            faces.append([tuple(int(y) - 1 for y in c.split("/")[:2]) for c in line.split()[1:]])
    return pts, uvs, faces


if os.path.isdir(EYE_PROXY):
    # MakeHuman's high-poly eyes with their photographic texture (CC0); the clear cornea
    # shell is dropped (it maps to the transparent corner of the texture)
    pts, puvs, pfaces = fit_proxy(EYE_PROXY, "Eyes")
    keep = [f for f in pfaces if not all(puvs[t][0] > 0.82 and puvs[t][1] < 0.18 for _, t in f)]
    used = sorted({v for f in keep for v, _ in f})
    remap = {v: k for k, v in enumerate(used)}
    mesh = bpy.data.meshes.new("Eyes")
    mesh.from_pydata([tuple(pts[v]) for v in used], [], [[remap[v] for v, _ in f] for f in keep])
    uvl = mesh.uv_layers.new(name="UVMap")
    li = 0
    for f in keep:
        for _, t in f:
            uvl.data[li].uv = puvs[t]
            li += 1
    for poly in mesh.polygons:
        poly.use_smooth = True
    mesh.update()
    eyes = bpy.data.objects.new("Eyes", mesh)
    bpy.context.scene.collection.objects.link(eyes)
    left_x = J("l-eye").x
    for poly in mesh.polygons:
        poly.material_index = 0 if (poly.center.x > 0) == (left_x > 0) else 1
    from PIL import Image as _Image
    _eye = np.asarray(_Image.open(os.path.join(MH_DATA, "eyes", "materials", "brown_eye.png")).convert("RGB").resize((512, 512)), dtype=np.float32) / 255.0
    EYE_TEX = (_eye, _eye)
    print("eyes: MakeHuman high-poly proxy, %d faces" % len(keep))
else:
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
    EYE_TEX = None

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
    from PIL import Image
    tex = np.ones((size, size, 3), dtype=np.float32) * base
    # blotches, then finer mottling, then pores
    for cells, amp in ((size // 32, 0.035), (size // 8, 0.022), (size // 2, 0.012)):
        noise = rng.normal(0, 1, (cells, cells)).astype(np.float32)
        n = np.asarray(Image.fromarray(noise).resize((size, size), Image.BICUBIC), dtype=np.float32)
        tex *= (1.0 + amp * n)[..., None]
    # a slightly redder tint in the blotches, as living skin has
    red = np.asarray(Image.fromarray(rng.normal(0, 1, (size // 16, size // 16)).astype(np.float32)).resize((size, size), Image.BICUBIC), dtype=np.float32)
    tex[..., 0] *= 1.0 + 0.02 * red
    tex[..., 2] *= 1.0 - 0.015 * red
    lips = mask("mpfb_lips.jpg", size)[..., None]
    ears = mask("mpfb_ears.jpg", size)[..., None]
    lids = mask("mpfb_eyelids.jpg", size)[..., None]
    nails = (mask("mpfb_fingernails.jpg", size) + mask("mpfb_toenails.jpg", size))[..., None]
    tex = tex * (1 - lips * 0.55) + (tex * np.array([0.86, 0.6, 0.58])) * lips * 0.55
    tex = tex * (1 - ears * 0.3) + np.array([0.82, 0.52, 0.44]) * ears * 0.3
    tex = tex * (1 - lids * 0.4) + np.array([0.6, 0.42, 0.36]) * lids * 0.4
    tex = tex * (1 - nails * 0.6) + np.array([0.9, 0.75, 0.7]) * nails * 0.6
    return np.clip(tex, 0, 1)


class _FacePainter:
    """Finds the UV of the face skin seen from the front at (x, z): a ray from in front of
    the head onto the body mesh, the UV interpolated inside the triangle it hits."""

    def __init__(self):
        from mathutils.bvhtree import BVHTree
        verts, tris, tri_uv = [], [], []
        index = {}
        for g, corners in FACES:
            if g != "body":
                continue
            ids = []
            for vi, ti in corners:
                if vi not in index:
                    index[vi] = len(verts)
                    verts.append(P(vi))
                ids.append((index[vi], ti))
            for k in range(1, len(ids) - 1):
                tri = (ids[0], ids[k], ids[k + 1])
                tris.append([a for a, _ in tri])
                tri_uv.append([UV[t] for _, t in tri])
        self.verts, self.tris, self.tri_uv = verts, tris, tri_uv
        self.bvh = BVHTree.FromPolygons(verts, tris)

    def uv(self, x, z, y_front):
        hit, _, idx, dist = self.bvh.ray_cast(Vector((x, y_front - 0.15, z)), Vector((0, 1, 0)), 0.3)
        if hit is None:
            return None
        a, b, c = (self.verts[i] for i in self.tris[idx])
        from mathutils.geometry import barycentric_transform
        w = barycentric_transform(hit, a, b, c, Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)))
        ua, ub, uc = (np.array(u) for u in self.tri_uv[idx])
        return ua * w.x + ub * w.y + uc * w.z, hit

    def scale(self, x, z, y_front):
        """UV units per metre around (x, z)."""
        h = 0.004
        a, b = self.uv(x - h, z, y_front), self.uv(x + h, z, y_front)
        if a is None or b is None:
            return 10.0
        return float(np.linalg.norm(a[0] - b[0]) / (a[1] - b[1]).length)


def eyebrows_into(tex, size):
    """Paints natural eyebrows: an arch over each eye, thick at the inner end and thinning
    to the tail, drawn as hundreds of short hair strokes (finer and more arched for the
    woman), plus a fine lash line along each upper eyelid."""
    from PIL import Image, ImageDraw, ImageFilter
    rng = np.random.default_rng(11 if FEMALE else 7)
    layer = Image.new("L", (size, size), 0)
    d = ImageDraw.Draw(layer)
    fp = _FacePainter()
    eye_l, eye_r = J("l-eye"), J("r-eye")
    mid_x = (eye_l.x + eye_r.x) * 0.5
    y_front = eye_l.y
    thick = (0.0024, 0.0008) if FEMALE else (0.0048, 0.0019)
    arch = 0.0058 if FEMALE else 0.0032
    width = float(os.environ.get("BROW_W", "0.040"))
    base = float(os.environ.get("BROW_Z", "0.0128"))
    inner = float(os.environ.get("BROW_IN", "0.0165"))
    for eye in (eye_l, eye_r):
        inward = -1.0 if eye.x > mid_x else 1.0           # towards the nose
        upm = fp.scale(eye.x, eye.z + base, y_front)
        for k in range(700 if FEMALE else 1500):
            t = rng.random() ** 0.85                       # more hairs at the inner end
            x = eye.x + inward * inner - inward * width * t
            z = eye.z + base + arch * math.sin(math.pi * min(1.0, t * 1.2)) - 0.012 * max(0.0, t - 0.8)
            w = thick[0] + (thick[1] - thick[0]) * t
            z += rng.normal(0, w * 0.3)
            hit = fp.uv(x, z, y_front)
            if hit is None:
                continue
            (u, v), _ = hit
            # strokes lean up at the inner end, then follow the arch outwards
            lean = (1.2 - 1.0 * t)                          # radians from the horizontal
            ln = (0.0035 + rng.random() * 0.0025) * upm * size
            out = -inward                                   # +1: the tail is towards +x
            # image x follows +u; in this atlas +u goes with the character's -x on the face
            sx = -out if os.environ.get("BROW_FLIP") else out
            cx, cy = u * size, (1 - v) * size
            d.line([(cx, cy), (cx + math.cos(lean) * ln * sx, cy - math.sin(lean) * ln)],
                   fill=int(140 + 90 * rng.random()), width=max(1, size // 1000))
        # lash line on the upper lid
        for k in range(200):
            t = k / 199.0
            ang = math.pi * (0.04 + 0.92 * t)
            x = eye.x + math.cos(ang) * 0.0142
            z = eye.z + 0.0012 + math.sin(ang) * float(os.environ.get("LASH_H", "0.0068"))
            hit = fp.uv(x, z, y_front)
            if hit is None:
                continue
            (u, v), _ = hit
            r = (0.0006 + 0.0008 * math.sin(math.pi * t)) * upm * size
            d.ellipse([u * size - r, (1 - v) * size - r, u * size + r, (1 - v) * size + r], fill=230)
    layer = layer.filter(ImageFilter.GaussianBlur(size / 2400))
    a = np.asarray(layer, dtype=np.float32)[..., None] / 255.0
    brow = np.array([0.11, 0.075, 0.05])
    return tex * (1 - a * 0.9) + brow * a * 0.9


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
    colors = {"hair": np.array([0.07, 0.05, 0.035])}
    for k, layer in layers.items():
        if k not in colors:
            continue
        a = np.asarray(layer.filter(ImageFilter.GaussianBlur(1.2 if k != "hair" else 9.0)), dtype=np.float32)[..., None] / 255.0
        if k == "hair":
            a = a * 0.78          # a soft fade under the hairline, like short-cut hair
        out = out * (1 - a) + colors[k] * a
    return out


def scalp_soft(p):
    rel = p - Vector((0, EYE_Y, EYE_Z))
    if p.z < NECK.z + 0.02:
        return False
    front = rel.y < 0.035
    if front:
        return rel.z > 0.058
    return rel.z > (-0.02 if abs(p.x) > 0.055 else -0.065)


def face_tones_into(tex, size):
    """Life in the face: warmer cheeks, nose and ears, a shade under the eyes and, for the
    man, a light beard shadow. Painted per face of the mesh with soft falloffs, then blurred."""
    from PIL import Image, ImageDraw, ImageFilter
    eye_l, eye_r = J("l-eye"), J("r-eye")
    mid = (eye_l + eye_r) * 0.5
    zones = [
        # centre, radius (m), colour, strength
        (eye_l + Vector((0.012, -0.004, -0.038)), 0.028, (0.86, 0.46, 0.42), 0.22),
        (eye_r + Vector((-0.012, -0.004, -0.038)), 0.028, (0.86, 0.46, 0.42), 0.22),
        (mid + Vector((0.0, -0.03, -0.042)), 0.016, (0.85, 0.45, 0.4), 0.16),
        (eye_l + Vector((0.0, -0.004, -0.016)), 0.012, (0.42, 0.3, 0.32), 0.14),
        (eye_r + Vector((0.0, -0.004, -0.016)), 0.012, (0.42, 0.3, 0.32), 0.14),
    ]
    if not FEMALE:
        # chin, jaw line and upper lip
        zones += [(mid + Vector((0.0, -0.01, -0.115)), 0.045, (0.42, 0.36, 0.34), 0.28),
                  (mid + Vector((0.0, -0.035, -0.075)), 0.022, (0.42, 0.36, 0.34), 0.24)]
    out = tex.copy()
    for centre, radius, colour, strength in zones:
        layer = Image.new("L", (size, size), 0)
        d = ImageDraw.Draw(layer)
        for g, corners in FACES:
            if g != "body":
                continue
            pts = [P(vi) for vi, _ in corners]
            c = sum(pts, Vector((0, 0, 0))) / len(pts)
            if c.y > mid.y + 0.03:      # only the front of the head
                continue
            w = 1.0 - (c - centre).length / radius
            if w <= 0:
                continue
            poly = [(UV[ti][0] * size, (1 - UV[ti][1]) * size) for _, ti in corners]
            d.polygon(poly, fill=int(255 * min(1.0, w * 1.6)))
        a = np.asarray(layer.filter(ImageFilter.GaussianBlur(size / 300)), dtype=np.float32)[..., None] / 255.0 * strength
        out = out * (1 - a) + np.array(colour) * a
    return out


skin_arr = paint_regions(face_tones_into(eyebrows_into(skin_texture(1024), 1024), 1024), 1024)
skin_img = image_from_array(TEXP + "_skin", skin_arr)
mat_skin = make_material("Skin", (1, 1, 1), 0.55, skin_img)
mat_shirt = make_material("Shirt", (0.08, 0.09, 0.1), 0.85)
mat_pants = make_material("Jeans", (1, 1, 1), 0.9, image_from_array(TEXP + "_denim", denim()))
mat_shoes = make_material("Sneakers", (0.92, 0.92, 0.9), 0.6)
mat_hair = make_material("Hair", (0.06, 0.04, 0.03), 0.7)
if EYE_TEX is not None:
    mat_eyes = make_material("EyeL", (1, 1, 1), 0.12, image_from_array(TEXP + "_eye_l", EYE_TEX[0]))
    mat_eyes_r = make_material("EyeR", (1, 1, 1), 0.12, image_from_array(TEXP + "_eye_r", EYE_TEX[1]))
else:
    mat_eyes = make_material("EyeL", (1, 1, 1), 0.15, image_from_array(TEXP + "_eye_l", iris(pupils[0])))
    mat_eyes_r = make_material("EyeR", (1, 1, 1), 0.15, image_from_array(TEXP + "_eye_r", iris(pupils[1])))
eyes.data.materials.append(mat_eyes)
eyes.data.materials.append(mat_eyes_r)
for obj, mat in ((body, mat_skin), (shirt, mat_shirt), (pants, mat_pants), (shoes, mat_shoes), (hair, mat_hair),
                 (hair_buzz, mat_hair)):
    obj.data.materials.append(mat)
# dark rubber soles
mat_sole = make_material("Sole", (0.12, 0.12, 0.13), 0.8)
shoes.data.materials.append(mat_sole)
for poly in shoes.data.polygons:
    if all(shoes.data.vertices[v].co.z < 0.025 for v in poly.vertices):
        poly.material_index = 1

# ------------------------------------------------------------------ clean edges and hair styles

import bmesh
from mathutils import kdtree


def smooth_boundaries(obj, iters=14, lam=0.5):
    """Smooths the cut edges of a mesh (collar, sleeves, hem, hairline): the base mesh's
    faces leave a zigzag where a garment stops."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    nb = {}
    for v in bm.verts:
        if v.is_boundary:
            nb[v] = [e.other_vert(v) for e in v.link_edges if e.is_boundary]
    for _ in range(iters):
        new = {}
        for v, ns in nb.items():
            if len(ns) == 2:
                new[v] = v.co.lerp((ns[0].co + ns[1].co) * 0.5, lam)
        for v, c in new.items():
            v.co = c
    loops = []
    seen = set()
    for v in nb:
        if v in seen or len(nb[v]) != 2:
            continue
        loop = [v]
        seen.add(v)
        prev, cur = None, v
        while True:
            nxt = [n for n in nb[cur] if n is not prev and len(nb.get(n, [])) == 2]
            if not nxt or nxt[0] in seen:
                break
            prev, cur = cur, nxt[0]
            loop.append(cur)
            seen.add(cur)
        if len(loop) >= 8:
            loops.append([x.co.copy() for x in loop])
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return loops


def taper_edge(obj, depth):
    """Pulls the rim of a cap towards the skin (two rings), so the hairline has no step."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.normal_update()
    rim = {v for v in bm.verts if v.is_boundary}
    ring = {e.other_vert(v) for v in rim for e in v.link_edges} - rim
    moves = [(v, depth) for v in rim] + [(v, depth * 0.45) for v in ring]
    for v, d in moves:
        v.co -= v.normal * d
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def tube(name, loops, radius, mat, closed=True, sides=6):
    """A thin round rib along each loop (finished hems, cuffs and collars)."""
    verts, faces = [], []
    for pts in loops:
        n = len(pts)
        base = len(verts)
        for i in range(n):
            p = pts[i]
            t = (pts[(i + 1) % n] - pts[i - 1]).normalized()
            a = t.orthogonal().normalized()
            b = t.cross(a).normalized()
            for k in range(sides):
                ang = 2 * math.pi * k / sides
                verts.append(p + (a * math.cos(ang) + b * math.sin(ang)) * radius)
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            for k in range(sides):
                k2 = (k + 1) % sides
                faces.append((base + i * sides + k, base + j * sides + k, base + j * sides + k2, base + i * sides + k2))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    mesh.uv_layers.new(name="UVMap")
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def head_frame():
    """Skull axis (x, y of its centre) and a lookup of the skull radius by direction and height."""
    pts = [P(i) for i in group_verts["body"] if P(i).z > NECK.z + 0.025]
    cx = sum(p.x for p in pts) / len(pts)
    cy = sum(p.y for p in pts) / len(pts)
    top = max(p.z for p in pts)
    bins = {}
    for p in pts:
        th = math.atan2(p.x - cx, p.y - cy)          # 0 = towards the back (+y)
        r = math.hypot(p.x - cx, p.y - cy)
        key = (int((th + math.pi) / (math.pi / 18)), int((top - p.z) / 0.01))
        bins[key] = max(bins.get(key, 0.0), r)
    def radius(th, z):
        kt = int((th + math.pi) / (math.pi / 18)) % 36
        kz = int((top - z) / 0.01)
        for dz in range(0, 40):
            for kk in (kz - dz, kz + dz):
                for t2 in (kt, (kt + 1) % 36, (kt - 1) % 36):
                    if (t2, kk) in bins and kk <= kz + 2:
                        return bins[(t2, kk)]
        return 0.09
    return cx, cy, top, radius


def hair_curtain(name, mat):
    """Long hair falling to the shoulders at the back and to the jaw on the sides, open on the
    face; worn with the short cap on top (which gives the hairline)."""
    cx, cy, top, radius = head_frame()
    cols, rows = 40, 26
    z_top = EYE_Z + 0.065
    verts, faces, uvs = [], [], []
    span = math.radians(112)
    for i in range(cols + 1):
        th = -span + 2 * span * i / cols
        back = math.cos(th)                       # 1 at the back, lower towards the face
        bottom = NECK.z - 0.13 * max(0.0, back) - 0.02 + (EYE_Z - 0.1 - NECK.z) * max(0.0, -back) * 1.3
        bottom -= 0.025 * (i % 2)                 # uneven tips
        for j in range(rows + 1):
            z = z_top + (bottom - z_top) * j / rows
            side = abs(math.sin(th))
            r = radius(th, max(z, NECK.z + 0.03)) + 0.009 - 0.004 * side + 0.008 * max(0.0, (z_top - z) / 0.25)
            verts.append(Vector((cx + math.sin(th) * r, cy + math.cos(th) * r, z)))
            uvs.append((i / cols * 4.0, j / rows))
    for i in range(cols):
        for j in range(rows):
            a = i * (rows + 1) + j
            faces.append((a, a + rows + 1, a + rows + 2, a + 1))
    # relax the sheet (the skull lookup leaves small steps), keeping the top row on the head
    for _ in range(6):
        new = list(verts)
        for i in range(1, cols):
            for j in range(1, rows + 1):
                k = i * (rows + 1) + j
                nb = [verts[k - rows - 1], verts[k + rows + 1], verts[k - 1]] + ([verts[k + 1]] if j < rows else [])
                avg = sum(nb, Vector((0, 0, 0))) / len(nb)
                new[k] = verts[k].lerp(avg, 0.5 if j < rows else 0.25)
        verts = new
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    uvl = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            uvl.data[li].uv = uvs[mesh.loops[li].vertex_index]
        poly.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    # two-sided: a copy turned inwards, so the inside of the curtain is never invisible
    mod = obj.modifiers.new("Solid", "SOLIDIFY")
    mod.thickness = 0.005
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier="Solid")
    obj.data.materials.append(mat)
    return obj


def ponytail(name, mat):
    cx, cy, top, radius = head_frame()
    z0 = EYE_Z + 0.03
    root = Vector((cx, cy + radius(0.0, z0) + 0.012, z0))
    pts = [root, root + Vector((0, 0.045, -0.03)), root + Vector((0, 0.07, -0.1)), root + Vector((0, 0.075, -0.2)), root + Vector((0, 0.07, -0.29))]
    radii = [0.03, 0.034, 0.03, 0.022, 0.008]
    verts, faces = [], []
    sides = 10
    for k, p in enumerate(pts):
        t = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
        a = t.cross(Vector((1, 0, 0))).normalized()
        b = t.cross(a).normalized()
        for s_ in range(sides):
            ang = 2 * math.pi * s_ / sides
            verts.append(p + (a * math.cos(ang) + b * math.sin(ang)) * radii[k])
    for k in range(len(pts) - 1):
        for s_ in range(sides):
            s2 = (s_ + 1) % sides
            faces.append((k * sides + s_, (k + 1) * sides + s_, (k + 1) * sides + s2, k * sides + s2))
    faces.append(tuple((len(pts) - 1) * sides + s_ for s_ in range(sides)))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        poly.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def bun(name, mat):
    cx, cy, top, radius = head_frame()
    z0 = EYE_Z + 0.06
    c = Vector((cx, cy + radius(0.0, z0) + 0.03, z0))
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=9, radius=0.048)
    for v in bm.verts:
        v.co = Vector((v.co.x, v.co.y * 0.8, v.co.z * 0.9)) + c
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        poly.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def hair_uvs(obj, tiles=6):
    """UVs that run from the crown down the head (V) and around it (U), so the strand
    texture of the game flows like combed hair. The seam at the back is unwrapped per face."""
    cx, cy, top, _ = head_frame()
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uvl = mesh.uv_layers[0]
    for poly in mesh.polygons:
        us = []
        for li in poly.loop_indices:
            p = mesh.vertices[mesh.loops[li].vertex_index].co
            u = (math.atan2(p.x - cx, p.y - cy) / (2 * math.pi) + 0.5) * tiles
            r = math.hypot(p.x - cx, p.y - cy)
            # arc length from the crown: the strands start at the top of the head
            v = (math.atan2(r, max(1e-4, p.z - (top - 0.1))) * 0.1 + max(0.0, (top - 0.1) - p.z)) / 0.16
            us.append([u, v])
        lo = min(u for u, _ in us)
        for uv in us:
            if uv[0] - lo > tiles * 0.5:
                uv[0] -= tiles
        for li, uv in zip(poly.loop_indices, us):
            uvl.data[li].uv = uv


def tube_uvs(obj, pts_axis_dir=Vector((0, 0, -1)), tiles=3):
    """Cylindrical UVs for the ponytail and the bun (around the tail and along it)."""
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uvl = mesh.uv_layers[0]
    c = sum((v.co for v in mesh.vertices), Vector((0, 0, 0))) / max(1, len(mesh.vertices))
    zmax = max(v.co.z for v in mesh.vertices)
    for poly in mesh.polygons:
        us = []
        for li in poly.loop_indices:
            p = mesh.vertices[mesh.loops[li].vertex_index].co
            u = (math.atan2(p.x - c.x, p.y - c.y) / (2 * math.pi) + 0.5) * tiles
            us.append([u, (zmax - p.z) / 0.16])
        lo = min(u for u, _ in us)
        for uv in us:
            if uv[0] - lo > tiles * 0.5:
                uv[0] -= tiles
        for li, uv in zip(poly.loop_indices, us):
            uvl.data[li].uv = uv


def finish_edges_and_hair():
    out = []
    shirt_loops = smooth_boundaries(shirt)
    pants_loops = smooth_boundaries(pants)
    smooth_boundaries(hair, iters=70, lam=0.6)
    smooth_boundaries(hair_buzz, iters=70, lam=0.6)
    taper_edge(hair, 0.0055)
    out.append(tube("ShirtRib", shirt_loops, 0.0055, mat_shirt))
    out.append(tube("PantsRib", pants_loops, 0.005, mat_pants))
    out.append(hair_curtain("HairLong", mat_hair))
    out.append(ponytail("HairTail", mat_hair))
    out.append(bun("HairBun", mat_hair))
    hair_uvs(hair)
    hair_uvs(hair_buzz, tiles=8)
    tube_uvs(out[-2])
    tube_uvs(out[-1], tiles=4)
    return out


def copy_weights_nearest(obj, source, only_head=False):
    """Skin weights for meshes that are not part of the base mesh: from the nearest vertex of
    'source' (ribs follow the garment); hair is rigid with the head."""
    if only_head:
        vg = obj.vertex_groups.new(name="head")
        vg.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
        return
    kd = kdtree.KDTree(len(source.data.vertices))
    for i, v in enumerate(source.data.vertices):
        kd.insert(v.co, i)
    kd.balance()
    names = {g.index: g.name for g in source.vertex_groups}
    groups = {}
    for v in obj.data.vertices:
        _, idx, _ = kd.find(v.co)
        for g in source.data.vertices[idx].groups:
            n = names[g.group]
            if n not in groups:
                groups[n] = obj.vertex_groups.new(name=n)
            groups[n].add([v.index], g.weight, "REPLACE")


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


arm_data = bpy.data.armatures.new(NAME + "Rig")
arm = bpy.data.objects.new(NAME, arm_data)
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

meshes = [body, shirt, pants, shoes, hair, hair_buzz, eyes]
extras = finish_edges_and_hair()   # ribs on the clothes, long hair, ponytail, bun
meshes += extras
for obj in meshes:
    if "base_indices" not in obj:
        continue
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
for obj in meshes:
    if "base_indices" not in obj:
        src = shirt if obj.name.startswith("Shirt") else pants if obj.name.startswith("Pants") else None
        copy_weights_nearest(obj, src, only_head=src is None)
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


# Rounder shoulders: MakeHuman's game rig leaves the top of the shoulder on the collarbone,
# so lowering the arms from the T-pose leaves a square shelf. Part of the collarbone weight
# goes to the upper arm, more and more towards the outside of the shoulder.
def shoulder_weights(obj, share=float(os.environ.get("SHOULDER_SHARE", "0.75"))):
    names = {g.index: g.name for g in obj.vertex_groups}
    for side, sx in (("l", 1.0), ("r", -1.0)):
        clav = obj.vertex_groups.get("clavicle_" + side)
        if clav is None:
            continue
        up = obj.vertex_groups.get("upperarm_" + side) or obj.vertex_groups.new(name="upperarm_" + side)
        x0 = abs(J(side + "-clavicle").x) * 0.6 + abs(J(side + "-shoulder").x) * 0.4
        x1 = abs(J(side + "-shoulder").x) + 0.02
        for v in obj.data.vertices:
            if v.co.x * sx <= 0:
                continue
            wc = next((g.weight for g in v.groups if g.group == clav.index), 0.0)
            if wc <= 0.0:
                continue
            t = min(1.0, max(0.0, (abs(v.co.x) - x0) / (x1 - x0)))
            t = t * t * (3 - 2 * t)
            moved = wc * t * share
            if moved <= 1e-4:
                continue
            wu = next((g.weight for g in v.groups if g.group == up.index), 0.0)
            clav.add([v.index], wc - moved, "REPLACE")
            up.add([v.index], wu + moved, "REPLACE")


for obj in meshes:
    shoulder_weights(obj)

# Shoulder correctives (pose space). The mesh goes to a T-pose for Unity's humanoid avatar,
# but skinning the arms back down from a T-pose squashes the shoulders into a square shelf.
# Lowered from MakeHuman's own pose (arms already half down) they keep a natural slope:
# shape keys store, in T-pose space, the difference between the two, and the game blends
# them in as the arms come down (ShoulderCorrectives.cs).
ARMS_DOWN = {"upperarm": Vector((0.17, 0.05, -1.0)), "lowerarm": Vector((0.1, -0.1, -1.0)), "hand": Vector((0.06, -0.05, -1.0))}
SHOULDER_DROP_DEG = math.degrees(math.atan2(1.0, math.hypot(0.17, 0.05)))


def pose_arms_down():
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    for side, sx in (("l", 1.0), ("r", -1.0)):
        for b in ("upperarm", "lowerarm", "hand"):
            d = ARMS_DOWN[b].copy()
            d.x *= sx
            align_bone(arm.pose.bones[b + "_" + side], d)
    bpy.ops.object.mode_set(mode="OBJECT")


def clear_pose():
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
    bpy.context.view_layer.update()


def evaluated_coords(obj):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(dg)
    m = ev.to_mesh()
    co = [v.co.copy() for v in m.vertices]
    ev.to_mesh_clear()
    return co


SHOULDER_PSD = os.environ.get("SHOULDER_PSD") == "1"
if SHOULDER_PSD:
    pose_arms_down()
    DOWN_FROM_ORIGINAL = {obj.name: evaluated_coords(obj) for obj in meshes}
    clear_pose()

if os.environ.get("STOP_BEFORE_T"):
    bpy.ops.wm.save_as_mainfile(filepath=os.environ["STOP_BEFORE_T"])
    sys.exit(0)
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

if SHOULDER_PSD:
    # shoulder corrective shape keys (see above). The target shape with the arms down is the
    # better of two: lowered from MakeHuman's own pose (SHOULDER_SOURCE=original) or lowered
    # from the T-pose then relaxed by Blender's Corrective Smooth around the shoulders, which
    # rounds the square shelf off while keeping the surface detail (default).
    SHOULDER_SOURCE = os.environ.get("SHOULDER_SOURCE", "smooth")
    ARM_LOW = ("lowerarm", "hand", "thumb", "index", "middle", "ring", "pinky")
    pose_arms_down()
    BONE_MATS = {pb.name: pb.matrix @ arm.data.bones[pb.name].matrix_local.inverted() for pb in arm.pose.bones}
    if SHOULDER_SOURCE == "smooth":
        for obj in meshes:
            names = {g.index: g.name for g in obj.vertex_groups}
            zone = obj.vertex_groups.new(name="ShoulderZone")
            for v in obj.data.vertices:
                wup = sum(g.weight for g in v.groups if names.get(g.group, "").startswith(("upperarm", "clavicle")))
                wlow = sum(g.weight for g in v.groups if names.get(g.group, "").startswith(ARM_LOW))
                w = min(1.0, wup * 1.8) * (1.0 - min(1.0, wlow * 2.0))
                if w > 0.01:
                    zone.add([v.index], w, "REPLACE")
            cs = obj.modifiers.new("ShoulderSmooth", "CORRECTIVE_SMOOTH")
            cs.vertex_group = "ShoulderZone"
            cs.iterations = int(os.environ.get("CS_ITER", "30"))
            cs.factor = 0.5
            cs.smooth_type = "LENGTH_WEIGHTED"
            cs.rest_source = "ORCO"
            cs.use_only_smooth = False
            cs.use_pin_boundary = True
        bpy.context.view_layer.update()
        DOWN_FROM_ORIGINAL = {obj.name: evaluated_coords(obj) for obj in meshes}
        for obj in meshes:
            obj.modifiers.remove(obj.modifiers["ShoulderSmooth"])
            obj.vertex_groups.remove(obj.vertex_groups["ShoulderZone"])
    clear_pose()
    fix_stats = []
    for obj in meshes:
        target = DOWN_FROM_ORIGINAL[obj.name]
        names = {g.index: g.name for g in obj.vertex_groups}
        dl, dr = [], []
        for v in obj.data.vertices:
            M = Matrix(((0.0, 0.0, 0.0, 0.0),) * 4)
            wsum = wup = wlow = 0.0
            for g in v.groups:
                n = names[g.group]
                if n in BONE_MATS and g.weight > 0.0:
                    M = M + BONE_MATS[n] * g.weight
                    wsum += g.weight
                    if n.startswith(("upperarm", "clavicle")):
                        wup += g.weight
                    elif n.startswith(ARM_LOW):
                        wlow += g.weight
            zero = Vector((0, 0, 0))
            if wsum < 1e-6 or wup <= 1e-4:
                dl.append(zero)
                dr.append(zero)
                continue
            M = M * (1.0 / wsum)
            delta = M.inverted_safe() @ target[v.index] - v.co
            mask = min(1.0, wup / wsum * 1.6) * (1.0 - min(1.0, wlow / wsum * 1.5))
            delta = delta * mask
            side = min(1.0, max(0.0, (v.co.x + 0.02) / 0.04))
            dl.append(delta * side)
            dr.append(delta * (1.0 - side))
        if not any(d.length > 1e-5 for d in dl + dr):
            continue
        obj.shape_key_add(name="Basis", from_mix=False)
        for name, deltas in (("ShoulderFixL", dl), ("ShoulderFixR", dr)):
            key = obj.shape_key_add(name=name, from_mix=False)
            for i, dv in enumerate(deltas):
                key.data[i].co = obj.data.vertices[i].co + dv
        fix_stats.append("%s %.1f mm" % (obj.name, 1000 * max(d.length for d in dl + dr)))
    print("shoulder correctives:", ", ".join(fix_stats), "drop %.0f deg" % SHOULDER_DROP_DEG)

rest = {b.name: b.matrix_local.copy() for b in arm.data.bones}
hips_height = rest["pelvis"].translation.z
print("hips height %.3f m" % hips_height)
json.dump({"hips_height": hips_height, "height": max(v.co.z for v in body.data.vertices), "shoulder_drop_deg": SHOULDER_DROP_DEG}, open(os.path.join(OUT, TEXP + "_info.json"), "w"))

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
CLAVICLE_FOLLOW = float(os.environ.get("CLAVICLE_FOLLOW", "0.15"))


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
    if not kids:
        # CMU hands: the finger and thumb joints start exactly at the wrist; the hand points
        # towards the next joints down the chain (index, thumb tip)
        for c in b.children:
            kids += [obj.matrix_world @ g.head_local for g in c.children]
        kids = [k for k in kids if (k - head).length > 1e-3]
    if kids:
        target = sum(kids, Vector((0, 0, 0))) / len(kids)
        return (target - head).normalized()
    return (m @ Vector((0, max(b.length, 1e-3), 0)) - head).normalized()


def retarget(bvh_file, action_name, start, end, step, in_place=True, heading="average", clamp_rise=False):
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
        # optional roll of the arm bones around themselves (ARM_TWIST, degrees); 0 matches
        # the CMU actors (palms towards the thighs when the arms hang)
        twist = Quaternion()
        if tname.startswith(("upperarm_", "lowerarm_", "hand_")):
            side = 1.0 if tname.endswith("_l") else -1.0
            angle = ARM_TWIST[0] if tname.startswith("upperarm_") else ARM_TWIST[1] if tname.startswith("lowerarm_") else ARM_TWIST[2]
            twist = Quaternion(tdir, math.radians(angle) * side)
        ref[tname] = twist @ swing @ srest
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
                if tname.startswith("clavicle_"):
                    # the CMU collarbones sit higher than ours: copied as they are, they
                    # shrug the shoulders into a square shelf. Only a little of their
                    # motion is kept.
                    delta = Quaternion().slerp(delta, CLAVICLE_FOLLOW)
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
                    rise = (h.z - s_stand) * scale
                    if clamp_rise:
                        rise = min(rise, 0.0)   # the game's physics does the jump; legs tuck under
                    desired.translation = rest["pelvis"].translation + Vector((off.x, off.y, rise))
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
    (os.environ.get("IDLE_CLIP", "111/111_28.bvh"), "Idle", int(os.environ.get("IDLE_A", "120")), int(os.environ.get("IDLE_B", "840"))),
    # one full stride each; the man walks with a steady, upright gait (subject 35, little hip
    # roll, feet a hip-width apart), the woman with subject 7's lighter step
    ("007/07_01.bvh", "Walk", 40, 172) if FEMALE else ("035/35_01.bvh", "Walk", 105, 241),
    ("009/09_01.bvh", "Run", 20, 108),
    # forward jump from take-off to landing (13_13); the hips never rise above standing height
    ("013/13_13.bvh", "Jump", 193, 269),
    # crash: thrown forward, landing face down (90_16 "fall on face")
    ("090/90_16.bvh", "Fall", 348, 520),
    # getting up from lying face down (111_06 "get up from floor", second half)
    ("111/111_06.bvh", "GetUp", 800, 1300),
]
scene = bpy.context.scene
scene.render.fps = 30
actions = []
for f, name, a, b in CLIPS:
    actions.append(retarget(f, name, a, b, 4, in_place=True, heading="lock" if name == "Fall" else "average",
                            clamp_rise=(name == "Jump")))

# ------------------------------------------------------------------ export

for obj in bpy.context.scene.objects:
    obj.select_set(obj == arm or obj in meshes)
bpy.context.view_layer.objects.active = arm
arm.animation_data.action = actions[0]
fbx = os.path.join(OUT, NAME + ".fbx")
bpy.ops.export_scene.fbx(
    filepath=fbx, use_selection=True, object_types={"ARMATURE", "MESH"},
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
    add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.5,
    path_mode="COPY", embed_textures=False, mesh_smooth_type="FACE", use_armature_deform_only=True,
    use_mesh_modifiers=False)
print("exported", fbx, os.path.getsize(fbx))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, TEXP + ".blend"))
