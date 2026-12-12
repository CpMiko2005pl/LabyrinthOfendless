"""Shared helpers for the scripted props (Blender 5.1, run headless).

Conventions: Blender units are metres, Z is up. Meshes are built in place with
the origin already where Unity needs it, and exported with the axis conversion
baked into the vertices, so in Unity the model is Y-up, scale 1, no rotation.
Blender -Y becomes Unity +Z (forward).

UVs: sweeps get real-world UVs (u round the profile, v along the path) and are
shelf-packed into a region of the 0..1 square, so texel density is even and
islands never overlap. Organic meshes use Smart UV Project.
"""
import bpy
import bmesh
import math
import os
import random
import sys
import tempfile
from mathutils import Vector, Matrix, Quaternion, noise

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
PROPS = os.path.join(ROOT, "Assets", "_Project", "Models", "Props")
SCRATCH = os.environ.get("PROPS_SCRATCH", os.path.join(tempfile.gettempdir(), "labyrinth_props"))

# texture set -> prop folder that holds it
SETS = {"rusty_iron": "iron_gibbet_cage", "bone": "bones", "wet_wood": "wall_torch", "dirty_cloth": "bedroll"}


def args():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _mats.clear()


def V(*a):
    return Vector(a if len(a) == 3 else a[0])


# ---------------------------------------------------------------- profiles
# All profiles are closed, counter-clockwise in the (N, B) plane.

def prof_round(n, rx=1.0, ry=None, jit=0.0, rnd=None):
    ry = rx if ry is None else ry
    rnd = rnd or random
    return [(rx * math.cos(2 * math.pi * i / n) * (1 + rnd.uniform(-jit, jit)),
             ry * math.sin(2 * math.pi * i / n) * (1 + rnd.uniform(-jit, jit))) for i in range(n)]


def prof_bar(hx, hy=None, ch=0.3):
    """Rectangle (half sizes hx, hy) with chamfered corners: hand-forged bar or strap."""
    hy = hx if hy is None else hy
    c = ch * min(hx, hy)
    return [(hx, -hy + c), (hx, hy - c), (hx - c, hy), (-hx + c, hy),
            (-hx, hy - c), (-hx, -hy + c), (-hx + c, -hy), (hx - c, -hy)]


# ---------------------------------------------------------------- paths

def wobble(pts, amp, freq=6.0, seed=0, pin_ends=False):
    """Hand-forged irregularity: displace path points by smooth noise."""
    off = Vector((seed * 13.7, seed * 5.3, seed * 9.1))
    out = []
    n = len(pts)
    for i, p in enumerate(pts):
        d = noise.noise_vector(p * freq + off) * amp
        if pin_ends and (i == 0 or i == n - 1):
            d = Vector()
        out.append(p + d)
    return out


def arc(center, r, a0, a1, n, axis_u=V(1, 0, 0), axis_v=V(0, 1, 0)):
    return [center + axis_u * (r * math.cos(a0 + (a1 - a0) * i / n)) + axis_v * (r * math.sin(a0 + (a1 - a0) * i / n))
            for i in range(n + 1)]


def lerp_path(pts, n):
    """Resample a polyline to n segments (uniform by length)."""
    L = [0.0]
    for a, b in zip(pts, pts[1:]):
        L.append(L[-1] + (b - a).length)
    out = []
    for i in range(n + 1):
        t = L[-1] * i / n
        k = 0
        while k < len(L) - 2 and L[k + 1] < t:
            k += 1
        f = (t - L[k]) / max(1e-9, L[k + 1] - L[k])
        out.append(pts[k].lerp(pts[k + 1], f))
    return out


def bezier(p0, p1, p2, p3, n):
    out = []
    for i in range(n + 1):
        t = i / n
        u = 1 - t
        out.append(p0 * u ** 3 + p1 * 3 * u * u * t + p2 * 3 * u * t * t + p3 * t ** 3)
    return out


# ---------------------------------------------------------------- mesh builder

class Island:
    def __init__(self, faces, group):
        self.faces = faces
        self.group = group


class MB:
    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.islands = []

    def face(self, verts, uvs, mat=0):
        f = self.bm.faces.new(verts)
        f.material_index = mat
        for lp, uv in zip(f.loops, uvs):
            lp[self.uv].uv = uv
        return f

    # ---- sweep a closed profile along a path
    def sweep(self, P, prof, scale=1.0, closed=False, caps=(True, True), up=None, mat=0, group="main",
              twist=0.0, cap_group=None):
        n = len(P)
        m = len(prof)
        P = [Vector(p) for p in P]
        T = []
        for i in range(n):
            if closed:
                d = P[(i + 1) % n] - P[(i - 1) % n]
            else:
                d = P[min(i + 1, n - 1)] - P[max(i - 1, 0)]
            T.append(d.normalized())
        N = []
        if callable(up):
            for i in range(n):
                h = Vector(up(i, P[i]))
                N.append((h - T[i] * h.dot(T[i])).normalized())
        else:
            h = Vector(up) if up is not None else (V(0, 0, 1) if abs(T[0].z) < 0.9 else V(1, 0, 0))
            N.append((h - T[0] * h.dot(T[0])).normalized())
            for i in range(1, n):
                q = N[-1] - T[i] * N[-1].dot(T[i])
                N.append(q.normalized())
            if closed:  # spread the transport mismatch round the loop
                q = (N[-1] - T[0] * N[-1].dot(T[0])).normalized()
                ang = math.atan2(T[0].dot(q.cross(N[0])), q.dot(N[0]))
                for i in range(n):
                    N[i] = Quaternion(T[i], ang * i / n) @ N[i]
        sc = [scale(i, n) if callable(scale) else scale for i in range(n)]
        sc = [(s, s) if isinstance(s, (int, float)) else s for s in sc]
        rings = []
        for i in range(n):
            tw = twist * i / max(1, n - 1)
            Ni = Quaternion(T[i], tw) @ N[i]
            Bi = T[i].cross(Ni)
            rings.append([self.bm.verts.new(P[i] + Ni * (x * sc[i][0]) + Bi * (y * sc[i][1])) for x, y in prof])
        # uv
        avg = (sum(s[0] for s in sc) / n + sum(s[1] for s in sc) / n) * 0.5
        uu = [0.0]
        for j in range(m):
            a, b = Vector(prof[j]), Vector(prof[(j + 1) % m])
            uu.append(uu[-1] + (b - a).length * avg)
        vv = [0.0]
        for i in range(1, n + (1 if closed else 0)):
            vv.append(vv[-1] + (P[i % n] - P[i - 1]).length)
        faces = []
        for i in range(n - 1 + (1 if closed else 0)):
            r0, r1 = rings[i], rings[(i + 1) % n]
            for j in range(m):
                j1 = (j + 1) % m
                faces.append(self.face((r0[j], r0[j1], r1[j1], r1[j]),
                                       ((uu[j], vv[i]), (uu[j + 1], vv[i]), (uu[j + 1], vv[i + 1]), (uu[j], vv[i + 1])),
                                       mat))
        self.islands.append(Island(faces, group))
        if not closed:
            for k, (ring, on) in enumerate(((rings[0], caps[0]), (rings[-1], caps[1]))):
                if not on:
                    continue
                vs = list(reversed(ring)) if k == 0 else list(ring)
                i = 0 if k == 0 else n - 1
                Bi = T[i].cross(N[i])
                o = P[i]
                sg = -1 if k == 0 else 1
                uvs = [(sg * (v.co - o).dot(N[i]), (v.co - o).dot(Bi)) for v in vs]
                f = self.face(vs, uvs, mat)
                self.islands.append(Island([f], cap_group or group))
        return rings

    def rivet(self, pos, nrm, r=0.008, h=0.005, sides=5, mat=0, group="main", seed=0):
        """Low dome (rivet or nail head) sitting on a surface."""
        nrm = Vector(nrm).normalized()
        a = nrm.orthogonal().normalized()
        b = nrm.cross(a)
        rnd = random.Random(seed)
        ph = rnd.uniform(0, 6.28)
        base, mid = [], []
        for i in range(sides):
            t = ph + 2 * math.pi * i / sides
            d = a * math.cos(t) + b * math.sin(t)
            k = 1 + rnd.uniform(-0.12, 0.12)
            base.append(self.bm.verts.new(pos - nrm * 0.0015 + d * r * k))
            mid.append(self.bm.verts.new(pos + nrm * h * 0.62 + d * r * 0.72 * k))
        top = self.bm.verts.new(pos + nrm * h)
        faces = []

        def puv(v):
            q = v.co - pos
            return (q.dot(a), q.dot(b))
        for i in range(sides):
            j = (i + 1) % sides
            faces.append(self.face((base[i], base[j], mid[j], mid[i]), [puv(v) for v in (base[i], base[j], mid[j], mid[i])], mat))
            faces.append(self.face((mid[i], mid[j], top), [puv(v) for v in (mid[i], mid[j], top)], mat))
        self.islands.append(Island(faces, group))

    # ---- uv packing
    def pack(self, region=(0, 0, 1, 1), groups=None, margin=0.005, rotate=True):
        uvl = self.uv
        items = []
        for isl in self.islands:
            if groups is not None and isl.group not in groups:
                continue
            us = [lp[uvl].uv.x for f in isl.faces for lp in f.loops]
            vs = [lp[uvl].uv.y for f in isl.faces for lp in f.loops]
            u0, v0 = min(us), min(vs)
            w, h = max(us) - u0, max(vs) - v0
            rot = rotate and h > w
            if rot:
                w, h = h, w
            items.append([isl, u0, v0, w, h, rot])
        items.sort(key=lambda it: -it[4])
        W, H = region[2] - region[0], region[3] - region[1]

        def layout(s):
            x = y = row = 0.0
            pos = []
            for it in items:
                w, h = it[3] * s + margin, it[4] * s + margin
                if w > W:
                    return None
                if x + w > W:
                    y += row
                    x = row = 0.0
                pos.append((x, y))
                x += w
                row = max(row, h)
            return pos if y + row <= H else None
        lo, hi = 0.0, 50.0
        for _ in range(40):
            mid = (lo + hi) * 0.5
            if layout(mid):
                lo = mid
            else:
                hi = mid
        s = lo
        pos = layout(s)
        for it, (x, y) in zip(items, pos):
            isl, u0, v0, w, h, rot = it
            for f in isl.faces:
                for lp in f.loops:
                    du, dv = lp[uvl].uv.x - u0, lp[uvl].uv.y - v0
                    if rot:
                        du, dv = dv, h - du
                    lp[uvl].uv = (region[0] + x + margin * 0.5 + du * s, region[1] + y + margin * 0.5 + dv * s)
        return s

    def obj(self, name, mats):
        me = bpy.data.meshes.new(name)
        self.bm.normal_update()
        self.bm.to_mesh(me)
        self.bm.free()
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        for mname in mats:
            me.materials.append(material(mname))
        return ob


# ---------------------------------------------------------------- objects

def select_only(objs):
    objs = objs if isinstance(objs, (list, tuple)) else [objs]
    bpy.context.view_layer.update()
    for o in bpy.context.scene.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = objs[0]


def smooth(ob, angle=40.0):
    ob.data.set_sharp_from_angle(angle=math.radians(angle))


def smart_uv(ob, angle=66.0, margin=0.006):
    select_only(ob)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=margin, area_weight=0.0, scale_to_bounds=False)
    bpy.ops.uv.pack_islands(rotate=True, margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")


def decimate(ob, tris):
    now = triangles(ob)
    if now <= tris:
        return
    md = ob.modifiers.new("dec", "DECIMATE")
    md.ratio = tris / now
    md.use_collapse_triangulate = True
    select_only(ob)
    bpy.ops.object.modifier_apply(modifier=md.name)


def triangles(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def transform(ob, M):
    ob.data.transform(M)
    ob.data.update()


def to_ground(ob, centre=True):
    """Origin at the base centre: bbox centre in X/Y, lowest point at Z = 0."""
    vs = [v.co for v in ob.data.vertices]
    mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    off = Vector(((mn.x + mx.x) / 2 if centre else 0, (mn.y + mx.y) / 2 if centre else 0, mn.z))
    transform(ob, Matrix.Translation(-off))


def dims(ob):
    vs = [v.co for v in ob.data.vertices]
    return tuple(max(getattr(v, a) for v in vs) - min(getattr(v, a) for v in vs) for a in "xyz")


def metaball_mesh(name, elems, res=0.003):
    """elems: list of dicts (type, co, r = wanted surface radius, size, rot, neg).
    Blender's metaball surface sits at 0.574 * radius with default threshold/stiffness."""
    mb = bpy.data.metaballs.new(name)
    mb.resolution = res
    mb.render_resolution = res
    ob = bpy.data.objects.new(name, mb)
    bpy.context.scene.collection.objects.link(ob)
    for e in elems:
        el = mb.elements.new(type=e.get("type", "BALL"))
        el.co = e["co"]
        el.radius = e["r"] / 0.574
        el.stiffness = e.get("stiff", 2.0)
        if "size" in e:
            el.size_x, el.size_y, el.size_z = e["size"]
        if "rot" in e:
            el.rotation = e["rot"]
        el.use_negative = e.get("neg", False)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob)
    bpy.data.metaballs.remove(mb)
    out = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(out)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=res * 0.05)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    return out


def capsule(a, b, r, **kw):
    """Metaball capsule between points a and b with surface radius r."""
    a, b = Vector(a), Vector(b)
    d = b - a
    q = Vector((1, 0, 0)).rotation_difference(d.normalized())
    e = {"type": "CAPSULE", "co": (a + b) / 2, "r": r, "size": (d.length / 2, 0, 0), "rot": q}
    e.update(kw)
    return e


def ball(c, r, **kw):
    e = {"type": "BALL", "co": Vector(c), "r": r}
    e.update(kw)
    return e


def ellipsoid(c, r, sx, sy, sz, rot=None, **kw):
    e = {"type": "ELLIPSOID", "co": Vector(c), "r": r, "size": (sx, sy, sz)}
    if rot is not None:
        e["rot"] = rot
    e.update(kw)
    return e


# ---------------------------------------------------------------- materials

_mats = {}


def tex_path(set_name, kind):
    return os.path.join(PROPS, SETS[set_name], "textures", f"{set_name}_{kind}_1k.png")


def material(set_name):
    if set_name in _mats:
        return _mats[set_name]
    m = bpy.data.materials.new(set_name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")

    def img(kind, data):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(tex_path(set_name, kind), check_existing=True)
        if data:
            n.image.colorspace_settings.name = "Non-Color"
        return n
    d = img("diff", False)
    a = img("arm", True)
    nm = img("nor_gl", True)
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(a.outputs["Color"], sep.inputs["Color"])
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = "RGBA"
    mul.blend_type = "MULTIPLY"
    mul.inputs[0].default_value = 1.0
    nt.links.new(d.outputs["Color"], mul.inputs[6])
    nt.links.new(sep.outputs[0], mul.inputs[7])
    nt.links.new(mul.outputs[2], bsdf.inputs["Base Color"])
    nt.links.new(sep.outputs[1], bsdf.inputs["Roughness"])
    nt.links.new(sep.outputs[2], bsdf.inputs["Metallic"])
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    _mats[set_name] = m
    return m


# ---------------------------------------------------------------- output

def export(objs, folder, name):
    objs = objs if isinstance(objs, (list, tuple)) else [objs]
    path = os.path.join(PROPS, folder, name + ".fbx")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    select_only(objs)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", use_mesh_modifiers=True, use_tspace=False,
                             path_mode="RELATIVE", add_leaf_bones=False, bake_anim=False)
    t = sum(triangles(o) for o in objs)
    d = dims(objs[0]) if len(objs) == 1 else None
    print(f"EXPORT {name}: {t} tris, dims {tuple(round(x, 3) for x in d) if d else '-'} -> {path}")
    return path


def preview(objs, name, view=(1.0, -1.25, 0.75), lens=50, samples=24):
    """512x512 Cycles CPU render, neutral grey background, soft light, three-quarter view."""
    objs = objs if isinstance(objs, (list, tuple)) else [objs]
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.render.resolution_x = sc.render.resolution_y = 512
    sc.render.film_transparent = False
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.exposure = -0.6
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.32, 0.32, 0.32, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    sc.world = world
    pts = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    c = (mn + mx) / 2
    rad = max((p - c).length for p in pts)
    cam_d = bpy.data.cameras.new("cam")
    cam_d.lens = lens
    cam = bpy.data.objects.new("cam", cam_d)
    sc.collection.objects.link(cam)
    dirv = Vector(view).normalized()
    dist = rad / math.sin(math.atan(18.0 / lens)) * 1.08
    cam.location = c + dirv * dist
    cam.rotation_euler = (-dirv).to_track_quat("-Z", "Y").to_euler()
    cam_d.clip_end = dist * 4
    sc.camera = cam
    key = bpy.data.lights.new("key", "AREA")
    key.energy = 120 * dist * dist
    key.size = dist * 0.8
    k = bpy.data.objects.new("key", key)
    sc.collection.objects.link(k)
    kd = Vector((-0.6, -1.0, 1.3)).normalized()
    k.location = c + kd * dist * 1.2
    k.rotation_euler = (-kd).to_track_quat("-Z", "Y").to_euler()
    fill = bpy.data.lights.new("fill", "AREA")
    fill.energy = 35 * dist * dist
    fill.size = dist
    f = bpy.data.objects.new("fill", fill)
    sc.collection.objects.link(f)
    fd = Vector((1.2, 0.4, 0.5)).normalized()
    f.location = c + fd * dist * 1.2
    f.rotation_euler = (-fd).to_track_quat("-Z", "Y").to_euler()
    # ground plane catches a contact shadow
    bpy.ops.mesh.primitive_plane_add(size=rad * 12, location=(c.x, c.y, mn.z - 0.0005))
    gp = bpy.context.active_object
    gm = bpy.data.materials.new("ground")
    gm.diffuse_color = (0.16, 0.16, 0.16, 1)
    gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.16, 0.16, 0.16, 1)
    gm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
    gp.data.materials.append(gm)
    os.makedirs(SCRATCH, exist_ok=True)
    sc.render.filepath = os.path.join(SCRATCH, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("PREVIEW", sc.render.filepath)
