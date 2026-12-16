"""
Electric Ride Simulator - scooter model generator (Blender, bpy 5.x).

Builds every scooter of the catalogue as a detailed, original 3D model and exports it as a
compact binary mesh file that the game loads at runtime:

    Assets/Resources/ElectricRide/Scooters/Meshes/<id>.bytes

The catalogue in Assets/Scripts/Scooter/ScooterCatalog.cs is the single source of truth:
wheel size, wheelbase, deck, handlebar, suspension travel, lights and colours are parsed
from it, so the models always match the physics.

Usage (from the repository root, with the bpy virtual environment):
    python tools/make_scooters.py                 # all models
    python tools/make_scooters.py storm_gt --preview out.png

Coordinates: modelled in Blender space (X right, Y forward, Z up). On export every part is
expressed in its pivot frame and converted to Unity space (X right, Y up, Z forward) with
the triangle winding reversed for Unity's left-handed convention.

Designs are original. Real scooters were only used as references for proportions.
"""
import math
import os
import re
import struct
import sys

import bpy  # noqa: E402  (bpy must be imported before bmesh)
import bmesh
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CATALOG = os.path.join(ROOT, "Assets", "Scripts", "Scooter", "ScooterCatalog.cs")
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "ElectricRide", "Scooters", "Meshes")
RAKE = math.radians(14.0)      # must match ScooterFactory.RakeDegrees
SPRING_LENGTH = 0.12           # canonical rear shock length (ScooterVisuals)
FORMAT_VERSION = 1


# =============================================================================== catalogue

NAMED_COLORS = {
    "Black": (0.10, 0.10, 0.11),
    "Graphite": (0.22, 0.23, 0.25),
    "White": (0.86, 0.87, 0.88),
}


def _split_args(s):
    out, depth, cur, quote = [], 0, "", False
    for ch in s:
        if ch == '"':
            quote = not quote
        if not quote:
            if ch in "([":
                depth += 1
            elif ch in ")]":
                depth -= 1
            elif ch == "," and depth == 0:
                out.append(cur.strip())
                cur = ""
                continue
        cur += ch
    if cur.strip():
        out.append(cur.strip())
    return out


def _num(s):
    return float(s.rstrip("f"))


def _color(s):
    if s in NAMED_COLORS:
        return NAMED_COLORS[s]
    m = re.match(r"new Color\(([^)]*)\)", s)
    vals = [_num(v.strip()) for v in m.group(1).split(",")]
    return tuple(vals[:3])


def load_catalog():
    src = open(CATALOG, encoding="utf-8").read()
    body = src[src.index("CreateDefaults()"):src.index("static ScooterSpec Make(")]
    specs = []
    for m in re.finditer(r"Make\((.*?)\),\s*(?=//|Make\(|\};)", body, re.S):
        a = _split_args(" ".join(m.group(1).split()))
        kw = {}
        pos = []
        for x in a:
            km = re.match(r"(\w+):\s*(.+)", x)
            if km and not x.startswith('"'):
                kw[km.group(1)] = km.group(2)
            else:
                pos.append(x)
        cat = int(pos[2])
        s = dict(
            id=pos[0].strip('"'), name=pos[1].strip('"'), cat=cat,
            drive=pos[7].split(".")[1], wheel_r=_num(pos[10]), tire_w=_num(pos[11]), wb=_num(pos[12]),
            deck_h=_num(pos[13]), deck_w=_num(pos[14]), bar_h=_num(pos[15]), bar_w=_num(pos[16]),
            stem=pos[17].split(".")[1], f_travel=_num(pos[18]), r_travel=_num(pos[19]),
            body=_color(pos[23]), accent=_color(pos[24]), deck=_color(pos[25]),
            offroad=kw.get("offroad") == "true", dual_lights=kw.get("dualLights") == "true",
            turn=kw.get("turn") == "true", admin=kw.get("admin") == "true",
        )
        s["deck_t"] = 0.045 + (0.09 - 0.045) * (cat - 1) / 4.0
        s["deck_l"] = s["wb"] - s["wheel_r"] * 2.0 - 0.07
        s["front_susp"] = s["f_travel"] >= 0.04
        s["rear_susp"] = s["r_travel"] >= 0.04
        specs.append(s)
    return specs


# =============================================================================== scene utils

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


MATERIALS = {
    # name: (base colour, metallic, roughness, emission strength)
    "paint": ((0.2, 0.2, 0.2), 0.35, 0.38, 0),
    "accent": ((0.2, 0.8, 0.5), 0.2, 0.35, 0),
    "deck_grip": ((0.035, 0.035, 0.04), 0.0, 0.95, 0),
    "rubber": ((0.03, 0.03, 0.032), 0.0, 0.7, 0),
    "tire": ((0.028, 0.028, 0.03), 0.0, 0.82, 0),
    "alu": ((0.62, 0.63, 0.65), 1.0, 0.32, 0),
    "steel": ((0.72, 0.72, 0.74), 1.0, 0.22, 0),
    "black": ((0.025, 0.025, 0.028), 0.6, 0.38, 0),
    "plastic": ((0.04, 0.04, 0.045), 0.0, 0.55, 0),
    "disc": ((0.78, 0.78, 0.8), 1.0, 0.25, 0),
    "caliper": ((0.8, 0.1, 0.1), 0.3, 0.3, 0),
    "spring": ((0.9, 0.4, 0.05), 0.4, 0.3, 0),
    "light_head": ((0.95, 0.95, 1.0), 0.0, 0.05, 0),
    "light_tail": ((0.6, 0.02, 0.02), 0.0, 0.15, 0),
    "stem_led": ((0.35, 1.0, 0.75), 0.0, 0.2, 0),
    "light_signal": ((0.9, 0.45, 0.02), 0.0, 0.15, 0),
    "screen": ((0.01, 0.012, 0.015), 0.0, 0.05, 0),
    "glow": ((0.2, 0.9, 0.6), 0.0, 0.3, 0),
    "reflector": ((0.95, 0.4, 0.02), 0.0, 0.2, 0),
    "cable": ((0.02, 0.02, 0.022), 0.0, 0.5, 0),
    "chrome": ((0.9, 0.9, 0.92), 1.0, 0.08, 0),
    # own slots so the Custom Lab can repaint them: wheel rims and spokes, handlebar grips
    "rim": ((0.62, 0.63, 0.65), 1.0, 0.32, 0),
    "grip": ((0.03, 0.03, 0.032), 0.0, 0.7, 0),
    "gold": ((0.83, 0.6, 0.2), 1.0, 0.25, 0),
    "carbon": ((0.045, 0.045, 0.05), 0.3, 0.3, 0),
    "visor": ((0.12, 0.14, 0.16), 0.0, 0.05, 0),
    "mirror": ((0.85, 0.87, 0.9), 1.0, 0.04, 0),
    "phone_screen": ((0.02, 0.04, 0.07), 0.0, 0.1, 0),
}


def make_materials(spec):
    for name, (col, met, rough, _) in MATERIALS.items():
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        c = col
        if name == "paint":
            c = spec["body"]
        elif name in ("accent", "glow"):
            c = spec["accent"]
        elif name == "caliper":
            c = spec["accent"] if spec["cat"] >= 3 else (0.05, 0.05, 0.055)
        elif name == "spring":
            c = spec["accent"]
        elif name == "rim" and spec.get("admin"):
            c = MATERIALS["gold"][0]
            met, rough = 1.0, 0.25
        elif name == "rim" and spec["cat"] >= 3:
            c = (0.025, 0.025, 0.028)
        bsdf.inputs["Base Color"].default_value = (c[0], c[1], c[2], 1)
        bsdf.inputs["Metallic"].default_value = met
        bsdf.inputs["Roughness"].default_value = rough
        if name in ("light_head", "light_tail", "glow", "light_signal"):
            bsdf.inputs["Emission Color"].default_value = (c[0], c[1], c[2], 1)
            bsdf.inputs["Emission Strength"].default_value = 2.0 if name != "glow" else 1.0


class Part:
    """A named group of objects exported together in one pivot frame."""

    def __init__(self, name, origin=Vector((0, 0, 0)), axes=None):
        self.name = name
        self.origin = Vector(origin)
        # columns: local X, local forward (Unity Z), local up (Unity Y) - in Blender space
        self.axes = axes or (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)))
        self.objects = []


class Builder:
    def __init__(self, spec):
        self.s = spec
        self.parts = {}
        self.meta = {}
        self.current = None

    def part(self, name, origin=(0, 0, 0), axes=None):
        if name not in self.parts:
            self.parts[name] = Part(name, Vector(origin), axes)
        self.current = self.parts[name]
        return self.current

    def add(self, obj, mat, lod=None):
        """lod=0: close-up detail only, lod=1: distant replacement only, None: both."""
        if lod is not None:
            obj["lod"] = lod
        obj.data.materials.clear()
        obj.data.materials.append(bpy.data.materials[mat])
        self.current.objects.append(obj)
        return obj


def link(obj):
    bpy.context.scene.collection.objects.link(obj)
    return obj


def mesh_obj(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return link(bpy.data.objects.new(name, me))


def finish(obj, bevel=0.0, segments=2, smooth_angle=35.0, angle_limit=30.0, weighted=False):
    """Bevels sharp edges, applies it and shades smooth by angle."""
    vl = bpy.context.view_layer
    for o in vl.objects:
        o.select_set(False)
    vl.objects.active = obj
    obj.select_set(True)
    if bevel > 0:
        mod = obj.modifiers.new("bevel", "BEVEL")
        mod.width = bevel
        mod.segments = segments
        mod.limit_method = "ANGLE"
        mod.angle_limit = math.radians(angle_limit)
        mod.use_clamp_overlap = True
        mod.harden_normals = False
        bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(smooth_angle))
    if weighted:
        mod = obj.modifiers.new("wn", "WEIGHTED_NORMAL")
        mod.keep_sharp = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    obj.select_set(False)
    return obj


# =============================================================================== primitives

def lathe(name, profile, segments, center=(0, 0, 0), axis="X", angle0=0.0, angle1=2 * math.pi,
          cap=False, displace=None):
    """
    Revolves a profile [(radius, axial), ...] around an axis through center.
    displace(theta, axial, radius) -> radial offset lets tyres get a real tread.
    """
    bm = bmesh.new()
    full = abs(angle1 - angle0 - 2 * math.pi) < 1e-6
    n_ring = segments if full else segments + 1
    rings = []
    c = Vector(center)
    for i in range(n_ring):
        th = angle0 + (angle1 - angle0) * i / segments
        ring = []
        for (rad, ax) in profile:
            rr = rad + (displace(th, ax, rad) if displace else 0.0)
            cy, sy = math.cos(th) * rr, math.sin(th) * rr
            if axis == "X":
                p = (ax, cy, sy)
            elif axis == "Z":
                p = (cy, sy, ax)
            else:  # "Y"
                p = (sy, ax, cy)
            ring.append(bm.verts.new(c + Vector(p)))
        rings.append(ring)
    for i in range(segments):
        a, b = rings[i], rings[(i + 1) % n_ring]
        for j in range(len(profile) - 1):
            try:
                bm.faces.new((a[j], b[j], b[j + 1], a[j + 1]))
            except ValueError:
                pass
    if cap and full:
        for j in (0, len(profile) - 1):
            try:
                bm.faces.new([rings[i][j] for i in range(n_ring)])
            except ValueError:
                pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mesh_obj(name, bm)


def box(name, size, center=(0, 0, 0), rot=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if rot is not None:
        bmesh.ops.rotate(bm, matrix=rot, verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(center), verts=bm.verts)
    return mesh_obj(name, bm)


def cylinder(name, radius, depth, center=(0, 0, 0), axis="Z", segments=24, radius2=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=radius,
                          radius2=radius if radius2 is None else radius2, depth=depth)
    if axis == "X":
        bmesh.ops.rotate(bm, matrix=Matrix.Rotation(math.pi / 2, 3, "Y"), verts=bm.verts)
    elif axis == "Y":
        bmesh.ops.rotate(bm, matrix=Matrix.Rotation(math.pi / 2, 3, "X"), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(center), verts=bm.verts)
    return mesh_obj(name, bm)


def oriented_cylinder(name, a, b, radius, segments=16, radius2=None):
    a, b = Vector(a), Vector(b)
    d = b - a
    obj = cylinder(name, radius, d.length, segments=segments, radius2=radius2)
    rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
    obj.data.transform(Matrix.Translation((a + b) / 2) @ rot)
    return obj


def extrude_profile(name, pts, x0, x1):
    """Side profile [(y, z), ...] (counter-clockwise seen from +X) extruded from x0 to x1."""
    bm = bmesh.new()
    left = [bm.verts.new((x0, y, z)) for (y, z) in pts]
    right = [bm.verts.new((x1, y, z)) for (y, z) in pts]
    bm.faces.new(list(reversed(left)))
    bm.faces.new(right)
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((left[i], left[j], right[j], right[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mesh_obj(name, bm)


def extrude_plan(name, pts, z0, z1):
    """Plan outline [(x, y), ...] extruded vertically."""
    bm = bmesh.new()
    lo = [bm.verts.new((x, y, z0)) for (x, y) in pts]
    hi = [bm.verts.new((x, y, z1)) for (x, y) in pts]
    bm.faces.new(list(reversed(lo)))
    bm.faces.new(hi)
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mesh_obj(name, bm)


def rounded_rect(w, l, r, n=6, cx=0.0, cy=0.0):
    pts = []
    corners = [(w / 2 - r, l / 2 - r, 0), (-w / 2 + r, l / 2 - r, 90), (-w / 2 + r, -l / 2 + r, 180), (w / 2 - r, -l / 2 + r, 270)]
    for (x, y, a0) in corners:
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((cx + x + math.cos(a) * r, cy + y + math.sin(a) * r))
    return pts


def curve_tube(name, points, radius, resolution=6, bevel_res=4, closed=False, ellipse=None, twist=0.0):
    """Smooth tube through points (Bezier with automatic handles), converted to a mesh."""
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions = "3D"
    cu.resolution_u = resolution
    cu.bevel_mode = "ROUND"
    cu.bevel_depth = radius
    cu.bevel_resolution = bevel_res
    cu.use_fill_caps = True
    sp = cu.splines.new("BEZIER")
    sp.bezier_points.add(len(points) - 1)
    for bp, p in zip(sp.bezier_points, points):
        bp.co = Vector(p)
        bp.handle_left_type = bp.handle_right_type = "AUTO"
    sp.use_cyclic_u = closed
    obj = link(bpy.data.objects.new(name, cu))
    if ellipse:
        obj.scale = (1, 1, 1)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(obj.evaluated_get(dg))
    bpy.data.objects.remove(obj)
    out = link(bpy.data.objects.new(name, me))
    if ellipse:
        # squash the cross-section: scale around the curve's mean line in the given axis
        sx, sy = ellipse
        c = sum((Vector(p) for p in points), Vector()) / len(points)
        for v in out.data.vertices:
            v.co.x = c.x + (v.co.x - c.x) * sx
    return out


def helix(name, base, axis_dir, coil_r, length, turns, wire, segments_per_turn=10):
    axis_dir = Vector(axis_dir).normalized()
    side = axis_dir.orthogonal().normalized()
    side2 = axis_dir.cross(side)
    pts = []
    n = int(turns * segments_per_turn)
    for i in range(n + 1):
        t = i / n
        a = t * turns * 2 * math.pi
        # closed coils at both ends like a real spring
        h = t * length
        pts.append(Vector(base) + axis_dir * h + (side * math.cos(a) + side2 * math.sin(a)) * coil_r)
    return poly_tube(name, pts, wire, 6)


def poly_tube(name, pts, radius, sides=8):
    """Tube along an explicit polyline (no curve smoothing), with parallel-transport frames."""
    bm = bmesh.new()
    rings = []
    prev_n = None
    for i, p in enumerate(pts):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = (pts[i + 1] - pts[i - 1]).normalized()
        if prev_n is None:
            n = t.orthogonal().normalized()
        else:
            n = (prev_n - t * prev_n.dot(t)).normalized()
        prev_n = n
        b = t.cross(n)
        ring = [bm.verts.new(p + (n * math.cos(2 * math.pi * k / sides) + b * math.sin(2 * math.pi * k / sides)) * radius)
                for k in range(sides)]
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(sides):
            k2 = (k + 1) % sides
            bm.faces.new((rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mesh_obj(name, bm)


def text_mesh(name, text, size, center, facing="+X", depth=0.0008, font_path=None):
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = text
    cu.size = size
    cu.extrude = depth
    cu.resolution_u = 2
    cu.align_x = "CENTER"
    cu.align_y = "CENTER"
    if font_path and os.path.exists(font_path):
        cu.font = bpy.data.fonts.load(font_path, check_existing=True)
    obj = link(bpy.data.objects.new(name, cu))
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(obj.evaluated_get(dg))
    bpy.data.objects.remove(obj)
    out = link(bpy.data.objects.new(name, me))
    # text is built in XY facing +Z; orient it
    if facing == "+X":
        m = Matrix.Rotation(math.pi / 2, 4, "Z") @ Matrix.Rotation(math.pi / 2, 4, "X")
    elif facing == "-X":
        m = Matrix.Rotation(-math.pi / 2, 4, "Z") @ Matrix.Rotation(math.pi / 2, 4, "X")
    elif facing == "+Y":
        m = Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Rotation(math.pi / 2, 4, "X")
    else:  # "-Y" readable from the front
        m = Matrix.Rotation(math.pi / 2, 4, "X")
    out.data.transform(Matrix.Translation(Vector(center)) @ m)
    return out


def solidify(obj, thickness, offset=-1.0):
    """Gives an open shell a thickness, so it is seen from both sides."""
    vl = bpy.context.view_layer
    for o in vl.objects:
        o.select_set(False)
    vl.objects.active = obj
    obj.select_set(True)
    mod = obj.modifiers.new("solid", "SOLIDIFY")
    mod.thickness = thickness
    mod.offset = offset
    mod.use_even_offset = True
    bpy.ops.object.modifier_apply(modifier=mod.name)
    obj.select_set(False)
    return obj


def grid_surface(name, rows, cols, point):
    """Quad grid through point(i, j) for i in 0..rows, j in 0..cols."""
    bm = bmesh.new()
    vs = [[bm.verts.new(point(i, j)) for j in range(cols + 1)] for i in range(rows + 1)]
    for i in range(rows):
        for j in range(cols):
            bm.faces.new((vs[i][j], vs[i][j + 1], vs[i + 1][j + 1], vs[i + 1][j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mesh_obj(name, bm)


def oriented_lathe(name, profile, segments, pos, direction):
    """A small lathe (lamp, mirror head) built around +Z and turned to face a direction."""
    o = lathe(name, profile, segments, (0, 0, 0), "Z", cap=False)
    m = Matrix.Translation(Vector(pos)) @ Vector((0, 0, 1)).rotation_difference(Vector(direction).normalized()).to_matrix().to_4x4()
    o.data.transform(m)
    return o


def join(objs, name):
    objs = [o for o in objs if o is not None]
    if len(objs) == 1:
        objs[0].name = name
        return objs[0]
    vl = bpy.context.view_layer
    for o in vl.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    vl.objects.active = objs[0]
    bpy.ops.object.join()
    objs[0].name = name
    objs[0].select_set(False)
    return objs[0]


def transform(obj, m):
    obj.data.transform(m)
    return obj


# =============================================================================== wheel

def tread_pattern(spec):
    """Returns (bands, segments, groove(i_angle, j_band) -> bool) for the tread heightfield."""
    if spec.get("admin"):
        # racing slick: smooth, two thin circumferential grooves
        return 10, 160, lambda i, j: j in (3, 6)
    if spec["offroad"] or spec["cat"] >= 4:
        lugs, per = (22, 5) if spec["cat"] < 5 else (24, 5)
        bands, segs = 10, lugs * per

        def g(i, j):
            k = i % per
            if 3 <= j <= 6:                       # centre blocks with a chevron offset
                return k < 2 or (j in (3, 6) and k == 2)
            if j == 0 or j == 9:
                return False                      # shoulder lugs run into the sidewall
            shift = per // 2 if j < 3 else 0
            return (i + shift) % per < 2
        return bands, segs, g
    bands, segs = 12, 34 * 4

    def h(i, j):
        if j in (3, 8):
            return True                           # circumferential grooves
        if j == 0 or j == 11 or 4 <= j <= 7:
            return False                          # solid centre rib and shoulders
        k = (i + (j if j < 6 else 11 - j)) % 4    # angled sipes on each side
        return k == 0
    return bands, segs, h


def build_tire(name, spec, center):
    """Sidewalls by revolution plus a real tread heightfield with vertical groove walls."""
    r, w = spec["wheel_r"], spec["tire_w"]
    hgt = r * (0.46 if spec["offroad"] else 0.40)
    rim = r - hgt
    a = w * 0.5
    at = a * (0.80 if spec["offroad"] else 0.74)     # tread half width
    depth = 0.0055 if spec["offroad"] else 0.0028
    bands, segs, groove = tread_pattern(spec)

    def crown(ax):
        u = ax / at
        return r - hgt * 0.10 * u * u

    # sidewall: bead -> bulge -> shoulder, as a smooth rounded section
    side = []
    n = 6
    top = crown(-at)
    for k in range(n + 1):
        t = k / n
        ang = -math.pi * 0.5 + math.pi * t            # -90 deg at the bead, +90 deg at the shoulder
        bulge = math.cos(ang)
        rad = rim + (top - rim) * (0.5 + 0.5 * math.sin(ang))
        ax = -(a * 0.72 + (a - a * 0.72) * bulge ** 0.7) if t < 0.5 else -(at + (a - at) * bulge ** 0.7)
        side.append((rad, ax))
    side[0] = (rim - 0.002, -a * 0.72)
    side[-1] = (top, -at)
    bm = bmesh.new()
    c = Vector(center)

    def P(th, rad, ax):
        return c + Vector((ax, math.cos(th) * rad, math.sin(th) * rad))

    def ring_faces(profile, mirror):
        rings = []
        for i in range(segs):
            th = 2 * math.pi * i / segs
            rings.append([bm.verts.new(P(th, rr, -ax if mirror else ax)) for (rr, ax) in profile])
        for i in range(segs):
            A, Bn = rings[i], rings[(i + 1) % segs]
            for j in range(len(profile) - 1):
                q = (A[j], Bn[j], Bn[j + 1], A[j + 1])
                bm.faces.new(tuple(reversed(q)) if mirror else q)
    ring_faces(side, False)
    ring_faces(side, True)
    # tread cells
    edges = [-at + 2 * at * j / bands for j in range(bands + 1)]
    H = [[-depth if groove(i, j) else 0.0 for j in range(bands)] for i in range(segs)]
    for i in range(segs):
        th0, th1 = 2 * math.pi * i / segs, 2 * math.pi * (i + 1) / segs
        # top faces: merge runs of equal height across the width (up to 3 cells)
        j = 0
        while j < bands:
            h = H[i][j]
            k = j + 1
            while k < bands and H[i][k] == h and k - j < 3:
                k += 1
            xs = edges[j:k + 1]
            for (x0, x1) in zip(xs[:-1], xs[1:]) if False else [(xs[0], xs[-1])]:
                v = [bm.verts.new(P(th0, crown(x0) + h, x0)), bm.verts.new(P(th1, crown(x0) + h, x0)),
                     bm.verts.new(P(th1, crown(x1) + h, x1)), bm.verts.new(P(th0, crown(x1) + h, x1))]
                bm.faces.new((v[0], v[3], v[2], v[1]))
            j = k
        for j in range(bands):
            x0, x1 = edges[j], edges[j + 1]
            h = H[i][j]
            if j + 1 < bands and H[i][j + 1] != h:
                h2 = H[i][j + 1]
                w4 = [bm.verts.new(P(th0, crown(x1) + h, x1)), bm.verts.new(P(th1, crown(x1) + h, x1)),
                      bm.verts.new(P(th1, crown(x1) + h2, x1)), bm.verts.new(P(th0, crown(x1) + h2, x1))]
                bm.faces.new(w4)
            i2 = (i + 1) % segs
            if H[i2][j] != h:
                h2 = H[i2][j]
                w4 = [bm.verts.new(P(th1, crown(x0) + h, x0)), bm.verts.new(P(th1, crown(x1) + h, x1)),
                      bm.verts.new(P(th1, crown(x1) + h2, x1)), bm.verts.new(P(th1, crown(x0) + h2, x0))]
                bm.faces.new(w4)
            if (j == 0 or j == bands - 1) and h < 0:
                xe = x0 if j == 0 else x1
                w4 = [bm.verts.new(P(th0, crown(xe), xe)), bm.verts.new(P(th1, crown(xe), xe)),
                      bm.verts.new(P(th1, crown(xe) + h, xe)), bm.verts.new(P(th0, crown(xe) + h, xe))]
                bm.faces.new(w4)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    obj = mesh_obj(name, bm)
    finish(obj, 0, smooth_angle=40)
    return obj, rim


def build_wheel(B, name, center, hub_motor, front):
    s = B.s
    r, w = s["wheel_r"], s["tire_w"]
    objs = []
    tire, rim_r = build_tire(name + "_tire", s, center)
    B.add(tire, "tire", lod=0)
    hgt = r - rim_r
    far = lathe(name + "_tire1", [(rim_r - 0.002, -w * 0.36), (rim_r + hgt * 0.5, -w * 0.5), (r - hgt * 0.1, -w * 0.4), (r, 0.0),
                                  (r - hgt * 0.1, w * 0.4), (rim_r + hgt * 0.5, w * 0.5), (rim_r - 0.002, w * 0.36)], 40, center, "X")
    finish(far, 0, smooth_angle=70)
    B.add(far, "tire", lod=1)
    # sidewall lettering ring (raised band)
    band = lathe(name + "_band", [(r - (r - rim_r) * 0.42, w * 0.47), (r - (r - rim_r) * 0.42, w * 0.49),
                                  (r - (r - rim_r) * 0.3, w * 0.49), (r - (r - rim_r) * 0.3, w * 0.47)], 96, center, "X")
    finish(band, 0, smooth_angle=60)
    B.add(band, "rubber", lod=0)
    # rim: barrel with flanges
    hw = w * 0.36
    rim = lathe(name + "_rim", [(rim_r - 0.012, -hw), (rim_r + 0.004, -hw), (rim_r + 0.006, -hw + 0.003),
                                (rim_r - 0.002, -hw + 0.006), (rim_r - 0.004, 0), (rim_r - 0.002, hw - 0.006),
                                (rim_r + 0.006, hw - 0.003), (rim_r + 0.004, hw), (rim_r - 0.012, hw),
                                (rim_r - 0.014, 0), (rim_r - 0.012, -hw)], 40, center, "X")
    finish(rim, 0.0012, smooth_angle=40)
    B.add(rim, "rim")
    c = Vector(center)
    if hub_motor:
        # hub motor: finned housing, side covers, bolt circles, axle nuts
        hr = rim_r * 0.80
        housing = lathe(name + "_motor", [(0.012, -w * 0.5), (hr * 0.55, -w * 0.5), (hr * 0.62, -w * 0.42),
                                          (hr, -w * 0.36), (hr, w * 0.36), (hr * 0.62, w * 0.42),
                                          (hr * 0.55, w * 0.5), (0.012, w * 0.5)], 40, center, "X", cap=True)
        finish(housing, 0.0015, smooth_angle=40)
        B.add(housing, "black")
        cap = lathe(name + "_cap", [(0.0, w * 0.5 + 0.004), (hr * 0.3, w * 0.5 + 0.004), (hr * 0.34, w * 0.5), (hr * 0.34, w * 0.46)],
                    32, center, "X", cap=False)
        finish(cap, 0, smooth_angle=40)
        B.add(cap, "alu")
        bolts = []
        for side in (-1, 1):
            for k in range(8):
                a = 2 * math.pi * (k + 0.5) / 8
                p = c + Vector((side * w * 0.5, math.cos(a) * hr * 0.42, math.sin(a) * hr * 0.42))
                bolts.append(cylinder(name + "_bolt", 0.0042, 0.004, p, "X", 6))
        bolt = join(bolts, name + "_bolts")
        finish(bolt, 0)
        B.add(bolt, "steel", lod=0)
        r_in = hr - 0.003
    else:
        # lightweight front hub with 5 twin spokes
        hub = lathe(name + "_hub", [(0.008, -w * 0.4), (0.026, -w * 0.4), (0.03, -w * 0.3), (0.03, w * 0.3),
                                     (0.026, w * 0.4), (0.008, w * 0.4)], 32, center, "X", cap=True)
        finish(hub, 0.001)
        B.add(hub, "alu")
        r_in = 0.026
    # axle nuts
    nuts = [cylinder(name + "_nut", 0.009, 0.01, c + Vector((sx * (w * 0.5 + 0.006), 0, 0)), "X", 6) for sx in (-1, 1)]
    nut = join(nuts, name + "_nuts")
    finish(nut, 0)
    B.add(nut, "steel", lod=0)
    # brake disc with vent holes and a carrier, on the left (-X)
    disc_r = min(rim_r * 0.95, r * 0.6)
    x = -(w * 0.5 + 0.007)
    build_disc(B, name, c + Vector((x, 0, 0)), disc_r, s["cat"])
    return dict(c=c, w=w, rim_r=rim_r, r_in=r_in, motor=hub_motor, cat=s["cat"])


RIM_DESIGNS = 4     # 0 = factory, 1 = star, 2 = fine spokes, 3 = turbine (Custom Lab)


def _ring_poly(c, pts_polar):
    """[(radius, angle)] around the wheel centre -> [(y, z)] for extrude_profile."""
    return [(c.y + rr * math.cos(a), c.z + rr * math.sin(a)) for (rr, a) in pts_polar]


def build_spokes(B, name, info, design):
    """Spokes between the hub (or the hub motor) and the rim, in one of the Custom Lab designs."""
    c, w, rim_r, r_in, motor = info["c"], info["w"], info["rim_r"], info["r_in"], info["motor"]
    R = rim_r - 0.008                    # sinks into the rim barrel
    xw = w * (0.25 if motor else 0.12)   # half width across the wheel
    objs, lows = [], []
    if design == 0:
        # factory: short split spokes on hub motors, 5 twin spokes on a plain hub
        if motor:
            n = 6 if info["cat"] <= 2 else 10
            for k in range(n):
                a = 2 * math.pi * k / n
                d = Vector((0, math.cos(a), math.sin(a)))
                t = Vector((0, -math.sin(a), math.cos(a)))
                p0, p1 = c + d * r_in, c + d * (rim_r - 0.01)
                objs.append(box(name + "_spoke", (w * 0.5, (p1 - p0).length, 0.011),
                                (p0 + p1) / 2, Matrix((Vector((1, 0, 0)), d, t)).transposed()))
        else:
            for k in range(5):
                for off in (-0.09, 0.09):
                    a = 2 * math.pi * k / 5 + off
                    d = Vector((0, math.cos(a), math.sin(a)))
                    t = Vector((0, -math.sin(a), math.cos(a)))
                    p0, p1 = c + d * r_in, c + d * (rim_r - 0.01)
                    objs.append(box(name + "_spoke", (w * 0.22, (p1 - p0).length, 0.008),
                                    (p0 + p1) / 2, Matrix((Vector((1, 0, 0)), d, t)).transposed()))
        sp = join(objs, name + "_spokes")
        finish(sp, 0.0015)
        B.add(sp, "rim")
        return
    if design == 1:
        # star: five wide Y spokes splitting before the rim
        hw_t, hw_a, spread = 0.1 * R, 0.05 * R, math.radians(15)
        r_mid = r_in + (R - r_in) * (0.42 if not motor else 0.3)
        r_c = r_mid + (R - r_mid) * 0.35
        for k in range(5):
            a0 = 2 * math.pi * k / 5
            poly = [(r_in, a0 - hw_t / r_in), (r_mid, a0 - hw_t / r_mid),
                    (R, a0 - spread - hw_a / R), (R, a0 - spread + hw_a / R), (r_c, a0),
                    (R, a0 + spread - hw_a / R), (R, a0 + spread + hw_a / R),
                    (r_mid, a0 + hw_t / r_mid), (r_in, a0 + hw_t / r_in)]
            o = extrude_profile(name + "_star", _ring_poly(c, poly), c.x - xw, c.x + xw)
            finish(o, min(0.002, xw * 0.2), segments=2, angle_limit=30)
            objs.append(o)
            lo = extrude_profile(name + "_star1", _ring_poly(c, poly), c.x - xw, c.x + xw)
            finish(lo, 0, smooth_angle=30)
            lows.append(lo)
    elif design == 2:
        # fine spokes laced tangentially, alternating sides
        n = 16
        for k in range(n):
            a = 2 * math.pi * k / n
            lean = 0.32 if k % 2 == 0 else -0.32
            side = (1 if (k // 2) % 2 == 0 else -1) * xw * 0.55
            p0 = c + Vector((side, math.cos(a) * r_in, math.sin(a) * r_in))
            p1 = c + Vector((side * 0.3, math.cos(a + lean) * R, math.sin(a + lean) * R))
            o = oriented_cylinder(name + "_wire", p0, p1, 0.0026 if not motor else 0.0032, 8)
            finish(o, 0)
            objs.append(o)
            nip = oriented_cylinder(name + "_nipple", p1 - (p1 - p0).normalized() * 0.008, p1, 0.0042, 8)
            finish(nip, 0)
            objs.append(nip)
    else:
        # turbine: seven curved blades
        n, sweep, steps = 7, 0.75, 9
        for k in range(n):
            a0 = 2 * math.pi * k / n
            left, right = [], []
            for i in range(steps + 1):
                t = i / steps
                rr = r_in + (R - r_in) * t
                a = a0 + sweep * (t ** 1.3)
                hw = (0.11 - 0.05 * t) * R
                left.append((rr, a - hw / rr))
                right.append((rr, a + hw / rr))
            o = extrude_profile(name + "_blade", _ring_poly(c, left + list(reversed(right))), c.x - xw * 0.85, c.x + xw * 0.85)
            finish(o, min(0.0018, xw * 0.2), segments=2, angle_limit=30)
            objs.append(o)
            lo = extrude_profile(name + "_blade1", _ring_poly(c, left + list(reversed(right))), c.x - xw * 0.85, c.x + xw * 0.85)
            finish(lo, 0, smooth_angle=30)
            lows.append(lo)
    sp = join(objs, name + "_spokes")
    if lows:
        # bevelled close up; the distant version keeps the plain outline (decimating thin
        # bevelled blades would flip faces)
        B.add(sp, "rim", lod=0)
        B.add(join(lows, name + "_spokes1"), "rim", lod=1)
    else:
        B.add(sp, "rim")


def build_disc(B, name, c, R, cat):
    inner = R * 0.68
    bm = bmesh.new()
    loops = []

    def circle(cx, cy, rad, n):
        vs = [bm.verts.new((0, cy + math.cos(2 * math.pi * k / n) * rad, cx + math.sin(2 * math.pi * k / n) * rad)) for k in range(n)]
        es = [bm.edges.new((vs[k], vs[(k + 1) % n])) for k in range(n)]
        return es
    edges = circle(0, 0, R, 48) + circle(0, 0, inner, 32)
    holes = 18 if cat >= 3 else 12
    for k in range(holes):
        a = 2 * math.pi * k / holes
        rr = inner + (R - inner) * (0.4 if k % 2 == 0 else 0.62)
        edges += circle(math.sin(a) * rr, math.cos(a) * rr, (R - inner) * 0.12, 8)
    bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=edges)
    faces = list(bm.faces)
    ext = bmesh.ops.extrude_face_region(bm, geom=faces)
    verts = [v for v in ext["geom"] if isinstance(v, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, vec=Vector((0.0035, 0, 0)), verts=verts)
    bmesh.ops.translate(bm, vec=c - Vector((0.00175, 0, 0)), verts=bm.verts)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    disc = mesh_obj(name + "_disc", bm)
    finish(disc, 0, smooth_angle=20)
    B.add(disc, "disc")
    carrier = cylinder(name + "_carrier", inner + 0.002, 0.005, c + Vector((0.002, 0, 0)), "X", 32)
    finish(carrier, 0.001)
    B.add(carrier, "black")
    bolts = [cylinder(name + "_dbolt", 0.0035, 0.004, c + Vector((-0.002, math.cos(a) * inner * 0.75, math.sin(a) * inner * 0.75)), "X", 6)
             for a in [2 * math.pi * k / 5 for k in range(5)]]
    bb = join(bolts, name + "_dbolts")
    finish(bb, 0)
    B.add(bb, "steel", lod=0)


def build_caliper(B, name, hub, disc_r, w, cat, front):
    """Two-piece brake caliper straddling the disc behind the axle (does not spin)."""
    x = -(w * 0.5 + 0.007)
    a = math.radians(130 if front else 50)    # position around the axle, from forward
    d = Vector((0, math.cos(a), math.sin(a)))
    tang = Vector((0, -math.sin(a), math.cos(a)))
    rot = Matrix((Vector((1, 0, 0)), tang, d)).transposed()
    big = cat >= 3
    L = 0.058 if big else 0.044
    p = Vector(hub) + Vector((x, 0, 0)) + d * (disc_r - 0.011)
    parts = []
    for side in (-1, 1):   # the two halves either side of the disc
        parts.append(box(name + "_cal", (0.011 if side < 0 else 0.014, L, 0.03), p + Vector((side * 0.0095, 0, 0)) + d * 0.002, rot))
    parts.append(box(name + "_bridge", (0.03, L * 0.8, 0.012), p + d * 0.016, rot))
    body = join(parts, name + "_caliper")
    finish(body, 0.0035, segments=3)
    B.add(body, "caliper")
    bolts = [cylinder(name + "_cb", 0.0035, 0.004, p + Vector((0.017, 0, 0)) + tang * (k * L * 0.32) - d * 0.004, "X", 6) for k in (-1, 1)]
    bb = join(bolts, name + "_cbolts")
    finish(bb, 0)
    B.add(bb, "steel", lod=0)


# =============================================================================== scooter

FONT = os.path.join(ROOT, "Assets", "Resources", "ElectricRide", "Fonts", "Montserrat-ExtraBold.ttf")


def family(s):
    if s["stem"] == "Sport":
        return "sport"
    if s["stem"] == "VBar":
        return "vbar"
    return "comfort" if (s["front_susp"] or s["cat"] >= 2) else "urban"


def screen_quad(name, center, right, up, w, h):
    """Display surface with 0..1 UVs (u to the rider's right, v up as the rider reads it)."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    c = Vector(center)
    corners = [c - right * w / 2 - up * h / 2, c + right * w / 2 - up * h / 2, c + right * w / 2 + up * h / 2, c - right * w / 2 + up * h / 2]
    vs = [bm.verts.new(p) for p in corners]
    f = bm.faces.new(vs)
    for loop, t in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
        loop[uv].uv = t
    # the screen must face the rider (normal = right x up)
    if f.normal.dot(right.cross(up)) < 0:
        f.normal_flip()
    return mesh_obj(name, bm)


def to_unity(v):
    return (v.x, v.z, v.y)


def build_scooter(s):
    B = Builder(s)
    make_materials(s)
    fam = family(s)
    r, w, wb = s["wheel_r"], s["tire_w"], s["wb"]
    dh, dt, dl, dw = s["deck_h"], s["deck_t"], s["deck_l"], s["deck_w"]
    bh, bw, cat = s["bar_h"], s["bar_w"], s["cat"]
    cosR, sinR = math.cos(RAKE), math.sin(RAKE)
    hubF, hubR = Vector((0, wb / 2, r)), Vector((0, -wb / 2, r))
    axis = Vector((0, -sinR, cosR))
    steer_axes = (Vector((1, 0, 0)), Vector((0, cosR, sinR)), axis)
    t01 = (cat - 1) / 4.0
    tube = 0.021 + (0.031 - 0.021) * t01           # stem radius
    legx = w / 2 + 0.016                          # fork / dropout plates offset
    rear_susp, front_susp = s["rear_susp"], s["front_susp"]
    deck_front, deck_rear = dl / 2, -dl / 2
    bottom = dh - dt
    race = bool(s.get("admin"))
    dark = "carbon" if race else "black"
    kick_end = None

    # ------------------------------------------------------------------ body
    B.part("body")
    # deck: side profile with a rounded nose, a slight belly and a kicked-up tail
    nose = 0.03 if fam == "urban" else 0.045
    prof = [(deck_rear, bottom + 0.008), (deck_rear + 0.03, bottom), (deck_front - nose, bottom),
            (deck_front, bottom + dt * 0.35), (deck_front, dh), (deck_rear, dh)]
    deck = extrude_profile("deck", prof, -dw / 2, dw / 2)
    finish(deck, min(0.012, dt * 0.28), segments=3, angle_limit=25)
    B.add(deck, "paint")
    # grip tape, slightly inset with rounded corners
    tape = extrude_plan("tape", rounded_rect(dw - 0.026, dl - 0.05, 0.02, 6, 0, (deck_front + deck_rear) / 2 - 0.005), dh - 0.0005, dh + 0.0022)
    finish(tape, 0.0008, angle_limit=40)
    B.add(tape, "deck_grip")
    # accent stripe and side LED strip
    for sx in (-1, 1):
        st = box("stripe", (0.002, dl * 0.82, dt * 0.16), (sx * (dw / 2 + 0.0005), -0.01, dh - dt * 0.38))
        finish(st, 0.0006)
        B.add(st, "accent")
        refl = box("refl", (0.003, 0.05, 0.012), (sx * (dw / 2 + 0.001), deck_rear + 0.06, dh - dt * 0.6))
        finish(refl, 0.001)
        B.add(refl, "reflector", lod=0)
    if cat >= 2:
        # battery belly and under-glow
        belly = extrude_plan("belly", rounded_rect(dw * 0.82, dl * 0.8, 0.025, 5, 0, -0.01), bottom - 0.03 - 0.01 * t01, bottom + 0.002)
        finish(belly, 0.006, segments=3)
        B.add(belly, dark)
        for sx in (-1, 1):
            g = box("glow", (0.004, dl * 0.68, 0.004), (sx * dw * 0.36, -0.01, bottom - 0.032 - 0.01 * t01))
            B.add(g, "glow")
    # deck screws
    screws = []
    for i in range(5):
        for sx in (-1, 1):
            screws.append(cylinder("screw", 0.0032, 0.003, (sx * (dw / 2 + 0.0008), deck_rear + 0.05 + i * (dl - 0.1) / 4, dh - dt * 0.72), "X", 6))
    sc = join(screws, "screws")
    finish(sc, 0)
    B.add(sc, "steel", lod=0)
    # name on the deck side
    for sx in (-1, 1):
        tx = text_mesh("name", s["name"].upper(), min(0.022, dt * 0.36), (sx * (dw / 2 + 0.0012), -0.02, dh - dt * 0.62),
                       "+X" if sx > 0 else "-X", font_path=FONT)
        B.add(tx, "accent" if fam != "urban" else "alu", lod=0)
    # charging port cover
    cp = box("port", (0.004, 0.034, dt * 0.4), (dw / 2 + 0.0015, deck_rear + 0.15, dh - dt * 0.5))
    finish(cp, 0.0012)
    B.add(cp, "rubber", lod=0)

    # head tube on the steering axis + neck rising from the deck
    head_lo = (r + 0.035) / cosR
    head_hi = head_lo + (0.10 + 0.07 * t01) / cosR
    hb, ht = hubF + axis * head_lo, hubF + axis * head_hi
    head = oriented_cylinder("head", hb - axis * 0.004, ht, tube * 1.55, 28)
    finish(head, 0.003, angle_limit=40)
    B.add(head, "paint")
    for (p, rr) in ((hb, tube * 1.7), (ht, tube * 1.7)):
        ring = oriented_cylinder("headring", p - axis * 0.006, p + axis * 0.006, rr, 28)
        finish(ring, 0.0015)
        B.add(ring, "black")
    nz0 = deck_front - 0.06
    if fam in ("urban", "comfort"):
        neck_w = 0.06 + 0.02 * t01
        nprof = [(nz0, bottom + 0.004), (deck_front + 0.01, bottom + 0.004), (hb.y + 0.02, hb.z - 0.03),
                 (hb.y + 0.012, hb.z + 0.035), (hb.y - 0.04, hb.z + 0.03), (nz0, dh)]
        neck = extrude_profile("neck", nprof, -neck_w / 2, neck_w / 2)
        finish(neck, 0.01, segments=3, angle_limit=25)
        B.add(neck, "paint")
    else:
        # twin plates with a cross brace (performance frames)
        for sx in (-1, 1):
            pw = 0.012 + 0.004 * t01
            nprof = [(nz0 - 0.04, bottom + 0.004), (deck_front + 0.02, bottom + 0.004), (hb.y + 0.03, hb.z - 0.03),
                     (hb.y + 0.02, hb.z + 0.05), (hb.y - 0.05, hb.z + 0.05), (nz0 - 0.04, dh)]
            plate = extrude_profile("plate", nprof, sx * 0.03 - pw / 2, sx * 0.03 + pw / 2)
            finish(plate, 0.004, segments=2, angle_limit=25)
            B.add(plate, "paint")
        brace = oriented_cylinder("brace", Vector((-0.04, deck_front - 0.01, dh + 0.015)), Vector((0.04, deck_front - 0.01, dh + 0.015)), 0.012, 16)
        finish(brace, 0.002)
        B.add(brace, "black")
        # LED ring on the neck
        lr = box("neckled", (0.064, 0.004, 0.006), (0, hb.y + 0.03, hb.z - 0.02))
        B.add(lr, "glow")

    # rear: tail section, fender and tail light (on the swing arm when the rear is suspended)
    if rear_susp:
        B.part("rear_arm", Vector((0, deck_rear + 0.06, dh - dt - 0.005)))
    fender_r = r + 0.024
    fender_c = hubR
    fw = w + 0.026
    fa0, fa1 = math.radians(52 if not rear_susp else 40), math.radians(172)
    fprof = [(fender_r, -fw / 2), (fender_r + 0.004, -fw / 2 + 0.006), (fender_r + 0.006, 0), (fender_r + 0.004, fw / 2 - 0.006),
             (fender_r, fw / 2), (fender_r - 0.003, fw / 2), (fender_r + 0.001, 0), (fender_r - 0.003, -fw / 2)]
    fender = lathe("rfender", fprof, 28, fender_c, "X", angle0=fa0, angle1=fa1)
    # lathe angle 0 = +Y (forward), 90 = up: fender from the top-front round to the back
    finish(fender, 0.0015, smooth_angle=40)
    B.add(fender, "paint" if fam != "sport" else dark)
    ta = math.radians(160)
    tail_p = fender_c + Vector((0, math.cos(ta), math.sin(ta))) * (fender_r + 0.006)
    tail = box("tail", (fw * 0.7, 0.012, 0.022), tail_p, Matrix.Rotation(-(math.pi - ta), 3, "X"))
    finish(tail, 0.003, segments=2)
    B.add(tail, "light_tail")
    flap_a = math.radians(176)
    fp = fender_c + Vector((0, math.cos(flap_a), math.sin(flap_a))) * fender_r
    flap = box("flap", (fw * 0.9, 0.004, 0.05), fp + Vector((0, -0.002, -0.026)))
    finish(flap, 0.001)
    B.add(flap, "rubber")
    B.part("body")
    if not rear_susp:
        # deck tail sweeping into the rear dropouts
        tprof = [(deck_rear + 0.02, bottom + 0.004), (deck_rear + 0.02, dh), (deck_rear - 0.035, dh - 0.004),
                 (hubR.y + 0.03, r + 0.035), (hubR.y - 0.015, r + 0.02), (hubR.y - 0.01, r - 0.02), (hubR.y + 0.045, r - 0.022)]
        for sx in (-1, 1):
            pl = extrude_profile("drop", tprof, sx * legx - 0.006, sx * legx + 0.006)
            finish(pl, 0.003, angle_limit=25)
            B.add(pl, "paint")
    else:
        # raised rear foot plate over the shock (performance models), on two struts
        kz = dh + 0.1 + 0.02 * t01
        y0, y1 = deck_rear + 0.085, deck_rear - 0.1
        kprof = [(y0, dh - 0.002), (y0, dh + 0.004), (y1 + 0.03, kz + 0.006), (y1, kz + 0.002), (y1, kz - 0.012),
                 (y1 + 0.03, kz - 0.009), (y0 - 0.04, dh - 0.006)]
        kp = extrude_profile("kick", kprof, -dw * 0.4, dw * 0.4)
        finish(kp, 0.004, segments=2, angle_limit=25)
        B.add(kp, "paint")
        slope = math.atan2(kz - dh, y0 - y1)
        ktape = box("ktape", (dw * 0.66, (y0 - y1) * 0.62, 0.003), (0, (y0 + y1) / 2 - 0.02, (dh + kz) / 2 + 0.012),
                    Matrix.Rotation(-slope, 3, "X"))
        finish(ktape, 0.001)
        B.add(ktape, "deck_grip")
        for sx in (-1, 1):
            strut = oriented_cylinder("strut", Vector((sx * dw * 0.3, deck_rear + 0.02, dh - 0.01)), Vector((sx * dw * 0.3, y1 + 0.02, kz - 0.01)), 0.008, 12)
            finish(strut, 0.001)
            B.add(strut, "black")
        top = Vector((0, deck_rear - 0.005, dh + 0.045))
        mt = box("shockmount", (0.045, 0.04, 0.03), top + Vector((0, 0.0, 0.012)))
        finish(mt, 0.006, segments=2)
        B.add(mt, "black")
        B.meta["spring_top"] = to_unity(top)
        kick_end = (y1 + 0.02, kz - 0.006)
        B.meta["spring_bottom"] = (0.0, 0.02, 0.06)

    # ------------------------------------------------------------------ kickstand (left side)
    kpiv = Vector((-dw / 2 - 0.006, -0.04, dh - dt))
    B.part("kickstand", kpiv)
    klen = dh - dt + 0.03
    leg = oriented_cylinder("kleg", kpiv + Vector((0, 0, -0.005)), kpiv + Vector((0, -0.01, -klen + 0.01)), 0.0075, 12, radius2=0.006)
    finish(leg, 0.001)
    B.add(leg, "black")
    foot = box("kfoot", (0.02, 0.04, 0.008), kpiv + Vector((0, -0.012, -klen + 0.004)))
    finish(foot, 0.003)
    B.add(foot, "rubber")
    kb = cylinder("kboss", 0.011, 0.016, kpiv, "X", 16)
    finish(kb, 0.002)
    B.add(kb, "black")
    B.meta["kickstand"] = to_unity(kpiv)

    # ------------------------------------------------------------------ steering assembly (rotates)
    B.part("steer", hubF, steer_axes)

    def A(d):            # point on the steering axis, d metres from the front axle
        return hubF + axis * d
    crown_d = (r + 0.03) / cosR
    bar_d = (bh - r) / cosR
    fwd = steer_axes[1]
    right = Vector((1, 0, 0))
    # fork crown
    crown = box("crown", (legx * 2 + 0.03, 0.05, 0.03), A(crown_d), Matrix((right, fwd, axis)).transposed())
    finish(crown, 0.008, segments=3)
    B.add(crown, "paint" if fam in ("urban", "comfort") else "black")
    upper_from = r * 0.62 / cosR if front_susp else 0.0
    for sx in (-1, 1):
        a0 = A(upper_from) + right * sx * legx
        a1 = A(crown_d) + right * sx * legx
        st = oriented_cylinder("stanchion", a0, a1, tube * (0.55 if front_susp else 0.62), 16)
        finish(st, 0.0012)
        B.add(st, "chrome" if front_susp else "paint")
        if front_susp and fam in ("vbar", "sport", "comfort"):
            hx = helix("fspring", a0 + axis * 0.012, axis, tube * 0.55 + 0.006, (crown_d - upper_from) - 0.03, 7 if fam != "comfort" else 6, 0.0026)
            B.add(hx, "spring")
    if fam == "sport":
        # second (lower) crown and twin stem tubes, motorcycle style
        crown2 = box("crown2", (0.11, 0.05, 0.026), A(head_hi + 0.05 / cosR), Matrix((right, fwd, axis)).transposed())
        finish(crown2, 0.007, segments=3)
        B.add(crown2, "black")
        for sx in (-1, 1):
            t = oriented_cylinder("stem", A(crown_d) + right * sx * 0.035, A(bar_d - 0.06) + right * sx * 0.035, tube * 0.62, 20)
            finish(t, 0.002)
            B.add(t, "paint")
        clamp_d = bar_d - 0.05
        top_clamp = box("tclamp", (0.11, 0.05, 0.03), A(clamp_d), Matrix((right, fwd, axis)).transposed())
        finish(top_clamp, 0.008, segments=3)
        B.add(top_clamp, "black")
        if not race:
            # LED strips along the outside of both fork tubes (switched on and off in the game)
            s0, s1 = head_hi + 0.05 / cosR + 0.03, bar_d - 0.085
            lat = 0.035 + tube * 0.62 + 0.0015
            for sx in (-1, 1):
                pts = [A(s0 + (s1 - s0) * k / 6) + right * sx * lat + fwd * 0.005 for k in range(7)]
                led = curve_tube("stemled", pts, 0.0034, 8, 1)
                finish(led, 0, smooth_angle=70)
                B.add(led, "stem_led")
                for p_end in (pts[0], pts[-1]):
                    cap = oriented_cylinder("ledcap", p_end - axis * 0.006, p_end + axis * 0.006, 0.0052, 10)
                    finish(cap, 0.001)
                    B.add(cap, "black")
    else:
        stem_top = bar_d - (0.13 if fam == "vbar" else 0.012)
        stem = oriented_cylinder("stem", A(crown_d), A(stem_top), tube, 28)
        # oval section: squash across X
        for v in stem.data.vertices:
            local = v.co - hubF
            along = local.dot(axis)
            perp = local - axis * along
            v.co = hubF + axis * along + Vector((perp.x * 0.82, perp.y, perp.z))
        finish(stem, 0.002, smooth_angle=50)
        B.add(stem, "paint")
        # folding mechanism above the head tube: hinge, clamp and latch lever
        fd = head_hi + 0.05
        hinge = box("hinge", (tube * 2.4, tube * 2.6, 0.06), A(fd), Matrix((right, fwd, axis)).transposed())
        finish(hinge, 0.006, segments=3)
        B.add(hinge, "black")
        pin = oriented_cylinder("pin", A(fd) - right * tube * 1.3 + fwd * tube * 0.6, A(fd) + right * tube * 1.3 + fwd * tube * 0.6, 0.006, 12)
        finish(pin, 0.001)
        B.add(pin, "steel")
        lever = box("latch", (0.016, 0.012, 0.075), A(fd + 0.01) + fwd * (tube * 1.4) + right * 0.0, Matrix((right, fwd, axis)).transposed())
        finish(lever, 0.004, segments=2)
        B.add(lever, "accent")
        if fam == "vbar":
            # V risers to the bar ends
            for sx in (-1, 1):
                p0 = A(stem_top - 0.01)
                p1 = A(bar_d) + right * sx * bw * 0.26
                rv = curve_tube("riser", [p0, (p0 + p1) / 2 + axis * 0.03, p1], tube * 0.72, 8, 4)
                finish(rv, 0, smooth_angle=60)
                B.add(rv, "paint")
            vc = box("vclamp", (0.07, 0.05, 0.04), A(stem_top), Matrix((right, fwd, axis)).transposed())
            finish(vc, 0.008, segments=3)
            B.add(vc, "black")
    # handlebar (horizontal in the world) with grips, levers, throttle, controls
    bar_c = A(bar_d)
    half = bw / 2
    bar_r = 0.0115 + 0.003 * t01
    if fam == "urban":
        bar = curve_tube("bar", [bar_c - right * half, bar_c - right * half * 0.5 + Vector((0, 0, 0.004)), bar_c + Vector((0, 0, 0.006)),
                                 bar_c + right * half * 0.5 + Vector((0, 0, 0.004)), bar_c + right * half], bar_r, 10, 4)
    else:
        bend = Vector((0, -0.02, 0.012))
        bar = curve_tube("bar", [bar_c - right * half + bend, bar_c - right * half * 0.55, bar_c, bar_c + right * half * 0.55,
                                 bar_c + right * half + bend], bar_r, 10, 4)
    finish(bar, 0, smooth_angle=60)
    B.add(bar, "paint" if fam == "urban" else "black")
    bc = box("barclamp", (0.06 if fam != "sport" else 0.09, 0.04, 0.035), bar_c, Matrix((right, fwd, axis)).transposed())
    finish(bc, 0.007, segments=3)
    B.add(bc, "black")
    # grips with ribs
    gl = 0.115
    rib = []
    nrib = 14
    for k in range(nrib + 1):
        u = k / nrib
        rr = 0.0165 + (0.0012 if k % 2 == 0 else 0.0) + (0.002 if k in (0, nrib) else 0)
        rib.append((rr, u * gl))
    rib = [(bar_r, 0)] + rib + [(0.0, gl)]
    for sx in (-1, 1):
        g = lathe("grip", rib, 18, (sx * (half - gl), bar_c.y if fam == "urban" else bar_c.y - 0.02, bar_c.z + (0.0 if fam == "urban" else 0.012)), "X")
        if sx < 0:
            for v in g.data.vertices:
                v.co.x = -(half - gl) - (v.co.x - (-(half - gl))) - gl + 0 if False else v.co.x
        finish(g, 0, smooth_angle=50)
        B.add(g, "grip")
        # bar end cap
        endc = cylinder("endcap", 0.018, 0.008, (sx * (half + 0.003), g.data.vertices[0].co.y, g.data.vertices[0].co.z), "X", 20)
        finish(endc, 0.002)
        B.add(endc, "alu" if cat >= 3 else "black")
    gy = bar_c.y if fam == "urban" else bar_c.y - 0.02
    gz = bar_c.z if fam == "urban" else bar_c.z + 0.012
    # grips are mirrored by building them from the inner end; fix the left one's direction
    # (lathe along +X: the left grip spans [-half, -half+gl])
    for o in B.current.objects:
        if o.name.startswith("grip") and o.data.vertices[0].co.x < 0:
            for v in o.data.vertices:
                v.co.x = -half + (v.co.x - (-(half - gl)))
    # brake levers (left and, on dual-brake models, right) + perches
    levers = ["L"] + (["R"] if cat >= 2 else [])
    for side in levers:
        sx = -1 if side == "L" else 1
        perch = box("perch", (0.032, 0.03, 0.03), (sx * (half - gl - 0.02), gy + 0.004, gz + 0.002))
        finish(perch, 0.005, segments=2)
        B.add(perch, "black")
        # flat blade from the pivot, a dogleg forward, then running along the grip
        xi, xo = half - gl - 0.012, half - 0.012
        outline = [(xi, 0.012), (xi + 0.012, 0.034), (xo - 0.03, 0.046), (xo, 0.042), (xo + 0.003, 0.034),
                   (xo - 0.03, 0.035), (xi + 0.016, 0.022), (xi + 0.008, 0.004)]
        pts = [(sx * x, gy + y) for (x, y) in outline]
        if sx < 0:
            pts = list(reversed(pts))
        lv = extrude_plan("lever", pts, gz - 0.006, gz + 0.004)
        finish(lv, 0.0025, segments=2, angle_limit=40)
        B.add(lv, "alu" if cat <= 2 else "black")
    # throttle: thumb paddle (urban) or trigger (performance) on the right
    if fam in ("urban", "comfort"):
        th = box("thumb", (0.03, 0.02, 0.03), (half - gl - 0.025, gy - 0.012, gz + 0.012), Matrix.Rotation(math.radians(-25), 3, "X"))
    else:
        th = box("trigger", (0.012, 0.03, 0.04), (half - gl - 0.005, gy + 0.03, gz - 0.006), Matrix.Rotation(math.radians(20), 3, "X"))
    finish(th, 0.004, segments=2)
    B.add(th, "black")
    if fam in ("urban", "comfort"):
        bell = lathe("bell", [(0.0, 0.014), (0.012, 0.012), (0.017, 0.004), (0.018, 0.0), (0.0, 0.0)], 24,
                     (-half + gl + 0.04, gy, gz + 0.012), "Z", cap=False)
        finish(bell, 0, smooth_angle=60)
        B.add(bell, "chrome")
    else:
        pod = box("pod", (0.035, 0.03, 0.026), (-(half - gl - 0.06), gy - 0.008, gz + 0.006))
        finish(pod, 0.005, segments=2)
        B.add(pod, "plastic")
        for k, mat in enumerate(("light_signal", "accent", "light_head")):
            bt = cylinder("btn", 0.0045, 0.004, (-(half - gl - 0.05) - k * 0.01, gy - 0.022, gz + 0.012), "Y", 10)
            finish(bt, 0)
            B.add(bt, "plastic" if mat == "light_head" else mat, lod=0)
    # display: integrated (urban) or a large TFT on a mount (others)
    view = (Vector((0, -0.62, 0.78))).normalized()           # facing up and back to the rider's eyes
    sright = Vector((1, 0, 0))
    sup = view.cross(sright).normalized() * -1
    if sup.dot(Vector((0, 1, 0))) < 0:
        sup = -sup
    if fam == "urban":
        sw, sh, depth = 0.06, 0.035, 0.016
        dcen = bar_c + Vector((0, -0.004, 0.022))
    else:
        sw, sh, depth = (0.1, 0.062, 0.02) if fam == "comfort" else (0.125, 0.075, 0.022)
        dcen = bar_c + Vector((0, -0.02, 0.05 if fam != "comfort" else 0.042))
        arm = oriented_cylinder("dmount", bar_c + Vector((0, 0, 0.01)), dcen - view * 0.01, 0.007, 12)
        finish(arm, 0.001)
        B.add(arm, "black")
    rot = Matrix((sright, sup, view)).transposed()
    housing = box("dhouse", (sw + 0.014, sh + 0.014, depth), dcen - view * depth * 0.5, rot)
    finish(housing, min(0.006, depth * 0.35), segments=3)
    B.add(housing, "plastic")
    scr = screen_quad("screen", dcen + view * 0.0004, sright, sup, sw, sh)
    B.add(scr, "screen")
    # headlights
    def lamp(pos, radius, direction, depth=0.04, mat="black"):
        d = Vector(direction).normalized()
        shell = lathe("lamp", [(0.0, -depth), (radius * 0.7, -depth), (radius * 1.08, -depth * 0.35), (radius * 1.1, 0.0),
                               (radius * 0.98, 0.002)], 28, (0, 0, 0), "Z", cap=False)
        lens = lathe("lens", [(radius * 0.98, 0.0016), (radius * 0.6, 0.004), (0.0, 0.0045)], 28, (0, 0, 0), "Z")
        ring = lathe("lring", [(radius * 1.12, -0.002), (radius * 1.12, 0.002), (radius * 0.96, 0.003)], 28, (0, 0, 0), "Z")
        m = Matrix.Translation(Vector(pos)) @ Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4()
        for o in (shell, lens, ring):
            o.data.transform(m)
            finish(o, 0, smooth_angle=50)
        B.add(shell, mat)
        B.add(lens, "light_head")
        B.add(ring, "chrome")
    light_dir = Vector((0, 1, -0.12))
    if fam == "urban":
        hp = bar_c + Vector((0, 0.03, -0.03))
        lamp(hp, 0.018, light_dir, 0.02, "plastic")
    elif fam == "comfort":
        hp = A(crown_d + 0.24) + fwd * (tube + 0.02)
        lamp(hp, 0.026, light_dir, 0.035)
        br = box("lbr", (0.02, 0.03, 0.02), hp - fwd * 0.02, Matrix((right, fwd, axis)).transposed())
        finish(br, 0.004)
        B.add(br, "black")
    elif fam == "vbar":
        hp = A(head_hi + 0.12) + fwd * (tube + 0.03)
        lamp(hp, 0.034, light_dir, 0.045)
        br = box("lbr", (0.025, 0.035, 0.02), hp - fwd * 0.03, Matrix((right, fwd, axis)).transposed())
        finish(br, 0.004)
        B.add(br, "black")
    elif race:
        hp = build_race_front(B, s, A, right, fwd, axis, crown_d, bar_d, lamp, light_dir)
    else:
        for sx in (-1, 1):
            p = A(bar_d - 0.11) + fwd * 0.06 + right * sx * 0.055
            lamp(p, 0.03, light_dir, 0.04)
        hp = A(bar_d - 0.11) + fwd * 0.06
        if s["name"].startswith("Hyperion"):
            # aero fairing around the stem front
            fair = lathe("fairing", [(0.0, 0.0), (0.07, 0.02), (0.11, 0.12), (0.1, 0.32), (0.0, 0.36)], 24,
                         (0, 0, 0), "Z", angle0=math.radians(-75), angle1=math.radians(75))
            m = Matrix.Translation(A(crown_d + 0.08)) @ Matrix((Vector((0, -1, 0)).cross(axis), Vector((0, 1, 0)) * 0 + fwd, axis)).transposed().to_4x4()
            fair.data.transform(Matrix.Translation(A(crown_d + 0.1) + fwd * 0.02) @ Matrix((right, fwd, axis)).transposed().to_4x4()
                                @ Matrix.Rotation(math.pi / 2, 4, "Z") @ Matrix.Scale(0.55, 4, Vector((1, 0, 0))))
            finish(fair, 0.002, smooth_angle=50)
            B.add(fair, "paint")
    if s["turn"]:
        for sx in (-1, 1):
            tsig = box("turn", (0.03, 0.016, 0.012), (sx * (half + 0.012), gy, gz - 0.002))
            finish(tsig, 0.004, segments=2)
            B.add(tsig, "light_signal")
    B.meta["headlight"] = tuple(round(x, 5) for x in steer_local(hp, hubF, steer_axes))
    # cables from the levers / throttle down the front of the stem to the crown
    sources = [Vector((-(half - gl - 0.02), gy + 0.01, gz)), Vector((half - gl - 0.02, gy + 0.01, gz))]
    if fam != "urban":
        sources.append(Vector((-(half - gl - 0.06), gy, gz)))
    for k, p0 in enumerate(sources):
        lane = right * ((k - 1) * 0.007)
        p1 = p0 + Vector((-0.4 * p0.x, 0.035, -0.035))
        if fam == "urban":
            # short loops entering the stem just below the bar
            pts = [p0, p1, A(bar_d - 0.07) + fwd * (tube + 0.006) + lane, A(bar_d - 0.13) + fwd * (tube * 0.6) + lane]
        else:
            # along the front of the stem down to the crown
            pts = [p0, p1, A(bar_d - 0.14) + fwd * (tube + 0.012) + lane, A(crown_d + 0.2) + fwd * (tube + 0.01) + lane,
                   A(crown_d + 0.03) + fwd * (tube + 0.008) + lane]
        cb = curve_tube("cable", pts, 0.0028 if k < 2 else 0.0035, 6, 1)
        finish(cb, 0, smooth_angle=70)
        B.add(cb, "cable")
    # stem branding
    tx = text_mesh("brand", s["name"].upper(), 0.02 if fam != "sport" else 0.024, (0, 0, 0), "-Y", font_path=FONT)
    tx.data.transform(Matrix.Translation(A(crown_d + (bar_d - crown_d) * 0.55) + fwd * (tube * (0.82 if fam != "sport" else 0.1) + 0.0012) + right * (0.0 if fam != "sport" else 0.0))
                      @ Matrix((right, fwd, axis)).transposed().to_4x4() @ Matrix.Rotation(math.pi / 2, 4, "Y") @ Matrix.Rotation(-math.pi / 2, 4, "Y") @ Matrix.Rotation(math.pi / 2, 4, "Y"))
    B.add(tx, "accent", lod=0)

    # Custom Lab accessories carried by the handlebar
    build_steer_accessories(B, s, hubF, steer_axes, A, right, fwd, axis, half, gl, gy, gz, bar_d, tube, fam, race)

    # ------------------------------------------------------------------ front wheel parts
    B.part("fork_lower", hubF, steer_axes)
    for sx in (-1, 1):
        if front_susp:
            lo = oriented_cylinder("lower", A(-0.012) + right * sx * legx, A(r * 0.8 / cosR) + right * sx * legx, tube * 0.8, 18)
            finish(lo, 0.002)
            B.add(lo, "paint" if fam != "sport" else "black")
            seal = oriented_cylinder("seal", A(r * 0.8 / cosR - 0.004) + right * sx * legx, A(r * 0.8 / cosR + 0.008) + right * sx * legx, tube * 0.82, 18)
            finish(seal, 0.001)
            B.add(seal, "rubber")
        else:
            lo = oriented_cylinder("dropout", A(-0.01) + right * sx * legx, A(0.03) + right * sx * legx, tube * 0.62, 12)
            finish(lo, 0.0015)
            B.add(lo, "paint")
        foot = box("axleblock", (0.012, 0.03, 0.03), hubF + right * sx * legx, Matrix((right, fwd, axis)).transposed())
        finish(foot, 0.004, segments=2)
        B.add(foot, "black")
    B.part("front_static", hubF)
    ffr = r + 0.024
    ffw = w + 0.022
    fprof2 = [(ffr, -ffw / 2), (ffr + 0.004, -ffw / 2 + 0.006), (ffr + 0.006, 0), (ffr + 0.004, ffw / 2 - 0.006),
              (ffr, ffw / 2), (ffr - 0.003, ffw / 2), (ffr + 0.001, 0), (ffr - 0.003, -ffw / 2)]
    ffender = lathe("ffender", fprof2, 24, hubF, "X", angle0=math.radians(30), angle1=math.radians(150))
    finish(ffender, 0.0015, smooth_angle=40)
    B.add(ffender, "paint" if fam != "sport" else dark)
    for sx in (-1, 1):
        rf = box("frefl", (0.003, 0.03, 0.012), hubF + Vector((sx * (legx + 0.008), 0.0, r * 0.5)))
        finish(rf, 0.001)
        B.add(rf, "reflector")
    disc_r = min((r - r * (0.46 if s["offroad"] else 0.40)) * 0.95, r * 0.6)
    build_caliper(B, "fcal", hubF, disc_r, w, cat, True)
    B.part("front_wheel", hubF)
    fw_info = build_wheel(B, "fw", hubF, s["drive"] in ("Front", "Dual"), True)
    for k in range(RIM_DESIGNS):
        B.part("front_spokes_%d" % k, hubF)
        build_spokes(B, "fs%d" % k, fw_info, k)

    # ------------------------------------------------------------------ rear wheel parts
    B.part("rear_static", hubR)
    build_caliper(B, "rcal", hubR, disc_r, w, cat, False)
    B.part("rear_wheel", hubR)
    rw_info = build_wheel(B, "rw", hubR, s["drive"] in ("Rear", "Dual"), False)
    for k in range(RIM_DESIGNS):
        B.part("rear_spokes_%d" % k, hubR)
        build_spokes(B, "rs%d" % k, rw_info, k)
    if rear_susp:
        piv = Vector((0, deck_rear + 0.06, dh - dt - 0.005))
        B.part("rear_arm")
        to_hub = hubR - piv
        for sx in (-1, 1):
            # tapered arm plate from the pivot to the axle
            n = to_hub.normalized()
            up = Vector((0, -n.z, n.y)) if n.y < 0 else Vector((0, n.z, -n.y))
            if up.z < 0:
                up = -up
            L = to_hub.length
            pts2d = [(0.0, -0.028), (L, -0.018), (L + 0.018, 0.0), (L, 0.018), (0.0, 0.028), (-0.022, 0.0)]
            pts = [(piv + n * u + up * v) for (u, v) in pts2d]
            arm = extrude_profile("arm", [(p.y, p.z) for p in pts], sx * legx - 0.008, sx * legx + 0.008)
            finish(arm, 0.004, segments=2, angle_limit=25)
            B.add(arm, "paint" if fam != "sport" else "black")
        pt = cylinder("pivot", 0.016, legx * 2 + 0.016, piv, "X", 20)
        finish(pt, 0.002)
        B.add(pt, "black")
        B.meta["arm_pivot"] = to_unity(piv)
        # canonical shock: from (0,0,0) up +Z, length SPRING_LENGTH
        B.part("rear_shock", Vector((0, 0, 0)))
        L = SPRING_LENGTH
        body_ = cylinder("damper", 0.011, L * 0.62, (0, 0, L * 0.64), "Z", 18)
        finish(body_, 0.002)
        B.add(body_, "black")
        rod = cylinder("rod", 0.005, L * 0.5, (0, 0, L * 0.26), "Z", 12)
        finish(rod, 0.0008)
        B.add(rod, "chrome")
        sp = helix("coil", Vector((0, 0, L * 0.1)), (0, 0, 1), 0.017, L * 0.78, 6, 0.0032)
        B.add(sp, "spring")
        for z in (0.0, L):
            eye = cylinder("eye", 0.008, 0.014, (0, 0, z), "X", 14)
            finish(eye, 0.001)
            B.add(eye, "alu")
        res = cylinder("reservoir", 0.008, L * 0.45, (0.02, 0, L * 0.7), "Z", 14)
        finish(res, 0.0015)
        B.add(res, "accent")
    build_rear_accessories(B, s, hubR, deck_rear, dh, dw, r, legx, rear_susp, kick_end)
    return B


RACE_FAIRING = [(0.06, 0.0), (0.088, 0.06), (0.104, 0.18), (0.11, 0.34), (0.104, 0.5), (0.088, 0.64), (0.062, 0.78),
                (0.032, 0.92), (0.0, 1.0)]
RACE_LAT = 1.05      # about as wide as it is deep
RACE_SQUARE = 3.2    # superellipse exponent: a flatter, more angular nose than a round shell


def _square(th):
    """Radius factor of the fairing's rounded-square cross-section at angle th (0 = forward)."""
    c, s_ = abs(math.cos(th)), abs(math.sin(th))
    return 1.0 / max(1e-6, (c ** RACE_SQUARE + s_ ** RACE_SQUARE) ** (1.0 / RACE_SQUARE))


def _fairing_radius(f):
    pts = RACE_FAIRING
    f = max(0.0, min(1.0, f))
    for (r0, a0), (r1, a1) in zip(pts, pts[1:]):
        if a0 <= f <= a1:
            t = (f - a0) / max(1e-6, a1 - a0)
            return r0 + (r1 - r0) * t
    return 0.0


def _fairing_shell(name, prof, angle, A, s_base, frame, shape, lift=0.0):
    """Shell (or strip) of the fairing: profile [(radius, axial)], over +-angle degrees."""
    o = lathe(name, [(rr + lift, ax) for (rr, ax) in prof], 44, (0, 0, 0), "Z", angle0=math.radians(-angle), angle1=math.radians(angle),
              displace=lambda th, ax, rad: rad * (_square(th) - 1.0))
    o.data.transform(Matrix.Translation(A(s_base)) @ frame @ shape)
    return o


def build_race_front(B, s, A, right, fwd, axis, crown_d, bar_d, lamp, light_dir):
    """The competition nose: an angular fairing around the fork, an LED light bar, a tinted visor, ADMIN lettering."""
    s_base = crown_d + 0.035
    L = (bar_d - 0.07) - s_base
    frame = Matrix((right, fwd, axis)).transposed().to_4x4()
    # lathe around +Z: angle 0 = +X -> turned to face forward, the lateral half scaled
    shape = Matrix.Rotation(math.pi / 2, 4, "Z") @ Matrix.Scale(RACE_LAT, 4, Vector((0, 1, 0)))
    prof = [(rr, f * L) for (rr, f) in RACE_FAIRING]
    fair = _fairing_shell("rfair", prof, 112, A, s_base, frame, shape)
    solidify(fair, 0.004)
    finish(fair, 0, smooth_angle=55)
    B.add(fair, "paint")
    # gold band low on the nose and a thin gold spine up its front
    f0, f1 = 0.1, 0.122
    band = _fairing_shell("rband", [(_fairing_radius(f0), f0 * L), (_fairing_radius(f1), f1 * L)], 112, A, s_base, frame, shape, 0.0012)
    solidify(band, 0.0012)
    finish(band, 0, smooth_angle=60)
    B.add(band, "accent")
    spine = [(_fairing_radius(f), f * L) for f in (0.46, 0.55, 0.64, 0.72)]
    sp = _fairing_shell("rspine", spine, 2.4, A, s_base, frame, shape, 0.0022)
    solidify(sp, 0.0012)
    finish(sp, 0, smooth_angle=60)
    B.add(sp, "accent", lod=0)
    # LED light bar across the nose (lit by the headlight switch) and a dark surround
    fl0, fl1 = 0.36, 0.42
    surround = _fairing_shell("rlbox", [(_fairing_radius(f), f * L) for f in (fl0 - 0.012, fl0, fl1, fl1 + 0.012)], 58, A, s_base, frame, shape, 0.0008)
    solidify(surround, 0.0012)
    finish(surround, 0, smooth_angle=60)
    B.add(surround, "black")
    bar = _fairing_shell("rlight", [(_fairing_radius(f), f * L) for f in (fl0, (fl0 + fl1) / 2, fl1)], 52, A, s_base, frame, shape, 0.0022)
    solidify(bar, 0.0012)
    finish(bar, 0, smooth_angle=60)
    B.add(bar, "light_head")
    s_l = s_base + (fl0 + fl1) / 2 * L
    hp = A(s_l) + fwd * (_fairing_radius((fl0 + fl1) / 2) + 0.006)
    # LED lines down both sides of the nose (switched on and off in the game)
    for a0, a1 in ((64.0, 67.5), (-67.5, -64.0)):
        prof = [(_fairing_radius(f), f * L) for f in (0.16, 0.26, 0.36, 0.46, 0.56, 0.64)]
        strip = lathe("rled", [(rr + 0.0022, ax) for (rr, ax) in prof], 6, (0, 0, 0), "Z", angle0=math.radians(a0), angle1=math.radians(a1),
                      displace=lambda th, ax, rad: rad * (_square(th) - 1.0))
        strip.data.transform(Matrix.Translation(A(s_base)) @ frame @ shape)
        solidify(strip, 0.0015)
        finish(strip, 0, smooth_angle=60)
        B.add(strip, "stem_led")
    # tinted visor rising from the nose to just above the bar
    s_v0, s_v1 = s_base + 0.66 * L, bar_d + 0.1
    rows, cols = 10, 12

    def visor_pt(i, j):
        t = i / rows
        u = j / cols * 2 - 1
        if t > 0.55:
            half_w = 0.095 * (0.38 + 0.62 * math.sqrt(max(0.0, 1 - ((t - 0.55) / 0.45) ** 2)))
        else:
            half_w = 0.095
        lat = u * half_w
        f = 0.098 * (1 - t) + 0.05 * t - 1.6 * lat * lat
        return A(s_v0 + (s_v1 - s_v0) * t) + fwd * f + right * lat
    vis = grid_surface("visor", rows, cols, visor_pt)
    solidify(vis, 0.003)
    finish(vis, 0, smooth_angle=60)
    B.add(vis, "visor")
    # ADMIN on both sides, wrapped onto the fairing
    s_t = s_base + 0.22 * L
    origin = A(s_base)
    for sx in (-1, 1):
        tx = text_mesh("admin", "ADMIN", 0.03, (0, 0, 0), "+X" if sx > 0 else "-X", depth=0.0009, font_path=FONT)
        tx.data.transform(Matrix.Translation(A(s_t) + fwd * 0.012) @ frame)
        for v in tx.data.vertices:
            d = v.co - origin
            lat, f, sa = d.dot(right), d.dot(fwd), d.dot(axis)
            rr = _fairing_radius(sa / L)
            # the side of the rounded-square section at this depth
            th = math.acos(max(-1.0, min(1.0, f / max(1e-4, rr * 1.2))))
            for _ in range(8):
                g = _square(th)
                th = math.acos(max(-1.0, min(1.0, f / max(1e-4, rr * g))))
            surf = RACE_LAT * rr * _square(th) * math.sin(th)
            v.co = origin + right * (sx * (surf + 0.002) + lat) + fwd * f + axis * sa
        B.add(tx, "accent", lod=0)
    return hp


# =============================================================================== Custom Lab accessories
# Each accessory is its own part (shown or hidden by the game). Index 0 of a slot is "none".

def build_steer_accessories(B, s, hubF, steer_axes, A, right, fwd, axis, half, gl, gy, gz, bar_d, tube, fam, race):
    cat = s["cat"]

    # ---- mirrors 1: round mirrors on stalks, clamped next to the brake perches
    B.part("acc_mirrors_1", hubF, steer_axes)
    for sx in (-1, 1):
        base = Vector((sx * (half - gl - 0.012), gy + 0.006, gz + 0.016))
        clamp = cylinder("mclamp", 0.0085, 0.016, base + Vector((0, 0, -0.004)), "Z", 14)
        finish(clamp, 0.0015)
        B.add(clamp, "black")
        p1 = base + Vector((sx * 0.03, -0.01, 0.09))
        p2 = base + Vector((sx * 0.08, -0.02, 0.165))
        stalk = curve_tube("mstalk", [base, p1, p2], 0.0055, 8, 3)
        finish(stalk, 0, smooth_angle=60)
        B.add(stalk, "black")
        head_c = p2 + Vector((sx * 0.012, -0.006, 0.012))
        facing = Vector((-sx * 0.12, -1.0, 0.1))
        R = 0.038
        shell = oriented_lathe("mshell", [(0.0, 0.02), (R * 0.75, 0.02), (R, 0.008), (R * 1.02, 0.0), (R * 0.94, -0.002)], 28,
                               head_c, -facing)
        finish(shell, 0, smooth_angle=50)
        B.add(shell, "black")
        glass = oriented_lathe("mglass", [(R * 0.93, 0.0), (0.0, 0.0008)], 28, head_c + facing.normalized() * 0.0015, facing)
        finish(glass, 0, smooth_angle=60)
        B.add(glass, "mirror")

    # ---- mirrors 2: bar-end mirrors hanging outside the grips
    B.part("acc_mirrors_2", hubF, steer_axes)
    for sx in (-1, 1):
        x0 = half + (0.02 if s["turn"] else 0.006)
        a0 = Vector((sx * x0, gy, gz))
        a1 = Vector((sx * (half + 0.055), gy - 0.008, gz - 0.02))
        arm = curve_tube("barm", [a0, (a0 + a1) / 2 + Vector((0, 0, 0.004)), a1], 0.0065, 6, 3)
        finish(arm, 0, smooth_angle=60)
        B.add(arm, "black")
        hc = Vector((sx * (half + 0.085), gy - 0.012, gz - 0.036))
        head = box("bhead", (0.085, 0.016, 0.05), hc)
        finish(head, 0.007, segments=3)
        B.add(head, "black")
        gl_ = box("bglass", (0.072, 0.002, 0.04), hc + Vector((0, -0.0085, 0)))
        finish(gl_, 0.003, segments=2)
        B.add(gl_, "mirror")

    # ---- windscreens (the competition model has its own visor)
    if not race:
        f0 = 0.118 if fam == "sport" else 0.082
        for k, (s0, s1, half_w, lean, curve) in ((1, (bar_d - 0.13, bar_d + 0.1, 0.11, 0.035, 2.2)),
                                                 (2, (bar_d - 0.2, bar_d + 0.3, 0.165, 0.07, 1.6))):
            B.part("acc_screen_%d" % k, hubF, steer_axes)
            rows, cols = 10, 14

            def pt(i, j, s0=s0, s1=s1, half_w=half_w, lean=lean, curve=curve):
                t = i / rows
                u = j / cols * 2 - 1
                w_t = half_w * (0.45 + 0.55 * math.sqrt(max(0.0, 1 - ((t - 0.6) / 0.4) ** 2))) if t > 0.6 else half_w * (0.9 + 0.1 * t / 0.6)
                lat = u * w_t
                f = f0 - lean * t - curve * lat * lat
                return A(s0 + (s1 - s0) * t) + fwd * f + right * lat
            scr = grid_surface("wscreen", rows, cols, pt)
            solidify(scr, 0.003)
            finish(scr, 0, smooth_angle=60)
            B.add(scr, "visor")
            # two brackets from the stem to the screen, and a black trim along the lower edge
            sb = s0 + 0.035
            for sx in (-1, 1):
                stem_x = 0.035 if fam == "sport" else 0.0
                p0 = A(sb) + right * sx * (stem_x + 0.012) + fwd * (tube * (0.62 if fam == "sport" else 0.9))
                p1 = A(sb) + right * sx * 0.05 + fwd * (f0 - lean * 0.15 - curve * 0.0025 - 0.002)
                br = oriented_cylinder("wbracket", p0, p1, 0.0045, 10)
                finish(br, 0.0006)
                B.add(br, "black")
            trim_pts = [pt(0, j) - fwd * 0.0015 for j in range(0, cols + 1, 2)]
            trim = curve_tube("wtrim", trim_pts, 0.003, 4, 2)
            finish(trim, 0, smooth_angle=60)
            B.add(trim, "black")

    # ---- phone mount on the back of the stem, below the bar
    B.part("acc_phone_1", hubF, steer_axes)
    s_p = bar_d - (0.24 if fam == "vbar" else 0.2)
    back = -fwd
    if fam == "sport":
        clamp = box("pclamp", (0.11, 0.03, 0.028), A(s_p) + back * 0.012, Matrix((right, fwd, axis)).transposed())
        finish(clamp, 0.006, segments=2)
        B.add(clamp, "black")
        root = A(s_p) + back * 0.03
    else:
        ring = oriented_cylinder("pring", A(s_p - 0.012), A(s_p + 0.012), tube + 0.006, 20)
        finish(ring, 0.002)
        B.add(ring, "black")
        root = A(s_p) + back * (tube + 0.008)
    n = Vector((0, -0.92, 0.38)).normalized()          # the screen faces the rider
    up = Vector((0, 0.38, 0.92)).normalized()
    pc = root + back * 0.05 + Vector((0, 0, 0.01))
    arm = oriented_cylinder("parm", root, pc + n * 0.004, 0.0065, 12)
    finish(arm, 0.001)
    B.add(arm, "black")
    rot = Matrix((Vector((1, 0, 0)), up, -n)).transposed()   # local X right, Y up the phone, Z into the phone
    cradle = box("pcradle", (0.084, 0.162, 0.012), pc - n * 0.002, rot)
    finish(cradle, 0.005, segments=2)
    B.add(cradle, "black")
    body = box("pbody", (0.074, 0.152, 0.009), pc + n * 0.006, rot)
    finish(body, 0.006, segments=3)
    B.add(body, "plastic")
    scr = screen_quad("pscreen", pc + n * 0.0107, Vector((1, 0, 0)), up, 0.066, 0.142)
    B.add(scr, "phone_screen")
    for sx in (-1, 1):
        claw = box("pclaw", (0.008, 0.03, 0.016), pc + Vector((sx * 0.043, 0, 0)) + n * 0.004, rot)
        finish(claw, 0.003, segments=2)
        B.add(claw, "accent")


def build_rear_accessories(B, s, hubR, deck_rear, dh, dw, r, legx, rear_susp, kick_end):
    """Top case (1) and rear wing (2), mounted on the deck tail (or the raised foot plate)."""
    lift = s["r_travel"] * 0.85 if rear_susp else 0.0
    if kick_end is not None:
        mount_y, mount_z = kick_end
    else:
        mount_y, mount_z = deck_rear - 0.02, dh - 0.004

    # ---- top case on a rack
    B.part("acc_rear_1")
    z0 = 2 * r + 0.055 + lift
    cy = hubR.y - 0.03
    W, D, H = 0.34, 0.3, 0.26
    shell = box("tcase", (W, D, H), (0, cy, z0 + H / 2))
    finish(shell, 0.03, segments=4, angle_limit=40)
    B.add(shell, "plastic")
    lid = box("tlid", (W + 0.004, D + 0.004, 0.014), (0, cy, z0 + H * 0.7))
    finish(lid, 0.006, segments=2)
    B.add(lid, "accent")
    refl = box("trefl", (0.13, 0.004, 0.035), (0, cy - D / 2 - 0.001, z0 + H * 0.42))
    finish(refl, 0.002)
    B.add(refl, "reflector")
    latch = box("tlatch", (0.05, 0.012, 0.03), (0, cy - D / 2 - 0.004, z0 + H * 0.7))
    finish(latch, 0.003)
    B.add(latch, "steel")
    for sx in (-1, 1):
        tx = text_mesh("tcase_txt", "ELECTRIC RIDE", 0.026, (sx * (W / 2 + 0.0008), cy, z0 + H * 0.4),
                       "+X" if sx > 0 else "-X", font_path=FONT)
        B.add(tx, "accent", lod=0)
    plate = box("rack", (0.26, 0.26, 0.012), (0, cy, z0 - 0.006))
    finish(plate, 0.003)
    B.add(plate, "black")
    for sx in (-1, 1):
        st = oriented_cylinder("rstrut", Vector((sx * 0.1, cy + 0.12, z0 - 0.01)), Vector((sx * dw * 0.3, mount_y, mount_z)), 0.0065, 10)
        finish(st, 0.001)
        B.add(st, "black")
        if not rear_susp:
            st2 = oriented_cylinder("rstrut2", Vector((sx * 0.11, cy - 0.11, z0 - 0.01)), Vector((sx * (legx + 0.006), hubR.y - 0.01, r + 0.03)), 0.0065, 10)
            finish(st2, 0.001)
            B.add(st2, "black")

    # ---- rear wing on two uprights
    B.part("acc_rear_2")
    zw = 2 * r + 0.1 + lift
    span = max(dw + 0.1, 0.32)
    le_y = hubR.y + 0.04
    aoa = math.radians(-12)
    foil = [(0.0, 0.0), (-0.01, 0.006), (-0.03, 0.009), (-0.07, 0.008), (-0.13, 0.002),
            (-0.13, -0.0015), (-0.07, -0.004), (-0.03, -0.005), (-0.01, -0.004)]
    pts = []
    for (y, z) in foil:
        yy = y * math.cos(aoa) + z * math.sin(aoa)
        zz = -y * math.sin(aoa) + z * math.cos(aoa)
        pts.append((le_y + yy, zw + zz))
    wing = extrude_profile("wing", pts, -span / 2, span / 2)
    finish(wing, 0.0015, segments=2, angle_limit=30)
    B.add(wing, "carbon")
    for sx in (-1, 1):
        ep = extrude_profile("endplate", [(le_y + 0.012, zw - 0.018), (le_y + 0.012, zw + 0.012), (le_y - 0.135, zw + 0.042),
                                          (le_y - 0.142, zw - 0.02)], sx * span / 2, sx * (span / 2 + 0.004))
        finish(ep, 0.0015, segments=2)
        B.add(ep, "carbon")
        edge = box("epedge", (0.0045, 0.12, 0.006), (sx * (span / 2 + 0.002), le_y - 0.065, zw + 0.03),
                   Matrix.Rotation(math.atan2(0.03, 0.147), 3, "X"))
        finish(edge, 0.001)
        B.add(edge, "accent")
        up_ = oriented_cylinder("wpost", Vector((sx * 0.07, mount_y, mount_z)), Vector((sx * 0.07, le_y - 0.05, zw - 0.006)), 0.008, 12)
        finish(up_, 0.0015)
        B.add(up_, "black")


def steer_local(p, origin, axes):
    d = Vector(p) - origin
    ex, ef, eu = axes
    return (d.dot(ex), d.dot(eu), d.dot(ef))


# =============================================================================== export

def evaluated_triangles(obj):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(dg)
    me = ev.to_mesh()
    me.calc_loop_triangles()
    normals = me.corner_normals
    uv_layer = me.uv_layers.active.data if me.uv_layers.active else None
    mw = obj.matrix_world
    nm = mw.to_3x3().inverted().transposed()
    tris = []
    for lt in me.loop_triangles:
        tri = []
        for li in lt.loops:
            v = me.vertices[me.loops[li].vertex_index].co
            n = normals[li].vector
            uv = uv_layer[li].uv if uv_layer else None
            tri.append((mw @ v, (nm @ n).normalized(), uv))
        tris.append(tri)
    ev.to_mesh_clear()
    return tris


def planar_uv(p, n):
    """Box projection (1 unit = 10 cm) when the mesh has no UVs."""
    an = (abs(n.x), abs(n.y), abs(n.z))
    if an[0] >= an[1] and an[0] >= an[2]:
        return (p.y * 10, p.z * 10)
    if an[1] >= an[2]:
        return (p.x * 10, p.z * 10)
    return (p.x * 10, p.y * 10)


def collect_part(part, decimate=None, lod=0):
    """Returns {material: (verts, indices)} in the part frame, Unity space."""
    ex, ef, eu = part.axes
    o = part.origin
    by_mat = {}
    for obj in part.objects:
        if obj.get("lod") is not None and obj.get("lod") != lod:
            continue
        use = obj
        if decimate is not None:
            use = obj.copy()
            use.data = obj.data.copy()
            link(use)
            n_faces = len(use.data.polygons)
            # accessories are many small pieces: simplify them too in the distant version
            limit = 60 if part.name.startswith("acc_") else 200
            if n_faces > limit:
                mod = use.modifiers.new("dec", "DECIMATE")
                mod.ratio = decimate if n_faces > 200 else max(decimate, 0.35)
                mod.use_collapse_triangulate = True
        mat = obj.data.materials[0].name if obj.data.materials else "paint"
        tris = evaluated_triangles(use)
        if use is not obj:
            bpy.data.objects.remove(use)
        verts, index, lookup = by_mat.setdefault(mat, ([], [], {}))
        for tri in tris:
            ids = []
            for (p, n, uv) in tri:
                d = p - o
                pu = (d.dot(ex), d.dot(eu), d.dot(ef))           # Unity (x, y, z)
                nu = (n.dot(ex), n.dot(eu), n.dot(ef))
                if uv is None:
                    uvv = planar_uv(d, n)
                else:
                    uvv = (uv.x, uv.y)
                key = (round(pu[0], 5), round(pu[1], 5), round(pu[2], 5),
                       round(nu[0], 3), round(nu[1], 3), round(nu[2], 3), round(uvv[0], 4), round(uvv[1], 4))
                k = lookup.get(key)
                if k is None:
                    k = len(verts)
                    lookup[key] = k
                    verts.append((pu, nu, uvv))
                ids.append(k)
            # reverse winding for Unity's left-handed space
            index.extend((ids[0], ids[2], ids[1]))
    return {m: (v, i) for m, (v, i, _) in by_mat.items()}


def write_string(f, s):
    b = s.encode("utf-8")
    f.write(struct.pack("<B", len(b)))
    f.write(b)


def export(B, path, lods=(None, 0.2)):
    stats = {}
    with open(path, "wb") as f:
        f.write(b"ERSM")
        f.write(struct.pack("<H", FORMAT_VERSION))
        f.write(struct.pack("<H", len(B.meta)))
        for k, v in B.meta.items():
            write_string(f, k)
            f.write(struct.pack("<B", len(v)))
            f.write(struct.pack("<%df" % len(v), *v))
        entries = []
        for name, part in B.parts.items():
            for lod, dec in enumerate(lods):
                entries.append((name, part, lod, dec))
        f.write(struct.pack("<H", len(entries)))
        for (name, part, lod, dec) in entries:
            # LOD1 of tiny parts = same mesh (decimation would destroy them)
            groups = collect_part(part, dec, lod)
            allv = [v for (vs, _) in groups.values() for v in vs]
            mn = [min(v[0][i] for v in allv) for i in range(3)] if allv else [0, 0, 0]
            mx = [max(v[0][i] for v in allv) for i in range(3)] if allv else [0, 0, 0]
            write_string(f, name)
            f.write(struct.pack("<B", lod))
            f.write(struct.pack("<6f", *mn, *mx))
            f.write(struct.pack("<B", len(groups)))
            for mat, (vs, idx) in groups.items():
                write_string(f, mat)
                f.write(struct.pack("<I", len(vs)))
                span = [max(1e-6, mx[i] - mn[i]) for i in range(3)]
                buf = bytearray()
                for (p, n, uv) in vs:
                    buf += struct.pack("<3H", *[int(round((p[i] - mn[i]) / span[i] * 65535)) for i in range(3)])
                for (p, n, uv) in vs:
                    buf += struct.pack("<3h", *[int(round(max(-1, min(1, n[i])) * 32767)) for i in range(3)])
                for (p, n, uv) in vs:
                    # textures tile, so wrapping keeps half-float precision
                    buf += struct.pack("<2e", math.fmod(uv[0], 64.0), math.fmod(uv[1], 64.0))
                f.write(buf)
                big = len(vs) > 65535
                f.write(struct.pack("<BI", 1 if big else 0, len(idx)))
                f.write(struct.pack("<%d%s" % (len(idx), "I" if big else "H"), *idx))
                stats.setdefault(lod, [0, 0])
                stats[lod][0] += len(vs)
                stats[lod][1] += len(idx) // 3
    return stats


# =============================================================================== preview

def preview(path, B, view="three_quarter", res=(1000, 750), samples=40, target=None, distance=None, lens=50):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = samples
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "AgX"
    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.42, 0.44, 0.47, 1)
    bg.inputs["Strength"].default_value = 0.25
    # floor
    floor = box("floor", (12, 12, 0.02), (0, 0, -0.01))
    fm = bpy.data.materials.new("floor")
    fm.use_nodes = True
    fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.32, 0.33, 0.35, 1)
    fm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.6
    floor.data.materials.append(fm)
    # studio lights
    for (loc, energy, size) in (((2.5, -2.5, 3.0), 420, 3), ((-3, 1, 2.2), 150, 4), ((0.5, 3, 1.5), 160, 2)):
        ld = bpy.data.lights.new("l", "AREA")
        ld.energy = energy
        ld.size = size
        lo = link(bpy.data.objects.new("l", ld))
        lo.location = loc
        lo.rotation_euler = (Vector((0, 0, 0.5)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    cam_d = bpy.data.cameras.new("c")
    cam_d.lens = lens
    cam = link(bpy.data.objects.new("c", cam_d))
    scene.camera = cam
    tgt = Vector(target) if target else Vector((0, 0, B.s["bar_h"] * 0.48))
    dist = distance or 2.6
    dirs = {
        "three_quarter": Vector((1.0, 0.85, 0.42)),
        "side": Vector((1.0, 0.0, 0.12)),
        "front": Vector((0.25, 1.0, 0.3)),
        "rear": Vector((0.6, -1.0, 0.45)),
        "rider": Vector((0.0, -0.55, 1.0)),
        "left": Vector((-1.0, 0.35, 0.3)),
    }
    cam.location = tgt + dirs[view].normalized() * dist
    cam.rotation_euler = (tgt - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def place_shock_for_preview(B):
    """The rear shock is exported in a canonical frame; show it where the game puts it."""
    if "rear_shock" not in B.parts or "spring_top" not in B.meta:
        return
    tu = B.meta["spring_top"]
    top = Vector((tu[0], tu[2], tu[1]))
    bo = B.meta["spring_bottom"]
    bottom = Vector((0, -B.s["wb"] / 2, B.s["wheel_r"])) + Vector((bo[0], bo[2], bo[1]))
    d = top - bottom
    m = Matrix.Translation(bottom) @ Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4() \
        @ Matrix.Scale(d.length / SPRING_LENGTH, 4, Vector((0, 0, 1)))
    for o in B.parts["rear_shock"].objects:
        o.matrix_world = m


def preview_sheet(path, B, views=("three_quarter", "side", "rear", "rider"), res=(640, 480), samples=20):
    import tempfile
    from PIL import Image
    place_shock_for_preview(B)
    files = []
    for v in views:
        f = os.path.join(tempfile.gettempdir(), "er_view_%s.png" % v)
        tgt = (0, 0.05, B.s["bar_h"] * 0.5) if v != "rider" else (0, B.s["wb"] * 0.35, B.s["bar_h"] * 0.85)
        dist = 2.3 if v != "rider" else 0.75
        preview(f, B, v, res, samples, target=tgt, distance=dist, lens=50 if v != "rider" else 35)
        files.append(f)
        # preview() adds lights, floor and camera each time: remove them for the next view
        for o in list(bpy.data.objects):
            if o.name.startswith(("floor", "l", "c")) and o.type in ("LIGHT", "CAMERA") or o.name == "floor":
                bpy.data.objects.remove(o)
    ims = [Image.open(f) for f in files]
    sheet = Image.new("RGB", (res[0] * 2, res[1] * ((len(ims) + 1) // 2)))
    for k, im in enumerate(ims):
        sheet.paste(im.convert("RGB"), ((k % 2) * res[0], (k // 2) * res[1]))
    sheet.save(path)


# =============================================================================== main

def main(argv):
    ids = [a for a in argv if not a.startswith("--") and not a.endswith(".png")]
    prev = [a for a in argv if a.endswith(".png")]
    specs = load_catalog()
    if ids:
        specs = [s for s in specs if s["id"] in ids]
    os.makedirs(OUT_DIR, exist_ok=True)
    for s in specs:
        reset_scene()
        B = build_scooter(s)
        path = os.path.join(OUT_DIR, s["id"] + ".bytes")
        stats = export(B, path)
        print("%-15s %s  %.0f KB  LOD0 %d verts %d tris  LOD1 %d verts %d tris" % (
            s["id"], family(s), os.path.getsize(path) / 1024, stats[0][0], stats[0][1], stats[1][0], stats[1][1]))
        if "--preview" in argv:
            for k, view in enumerate(prev[0].split(",") if False else ["three_quarter"]):
                preview(prev[0] if prev else "/tmp/%s.png" % s["id"], B, view)


if __name__ == "__main__":
    main(sys.argv[1:])
