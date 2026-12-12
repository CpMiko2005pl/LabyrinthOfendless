"""Standing dead trees for the Dead Forest, from two TRELLIS.2 image-to-3D meshes.

Input (git-ignored): AgentScripts/trellis_raw/dead_oak.ply and dead_ash.ply, shape
only, height 1, Z up, non-manifold, with fine voxel stair-stepping. Their source
pictures are Tools/trellis/inputs/dead_oak.png and dead_ash.png.

Per tree:
  1. high: keep the largest connected part, scale to metres (pivot on the trunk axis,
     lowest root 10 cm below ground), octree remesh at ~8 mm (merges near-touching pieces),
     keep the largest part again, Taubin smoothing, then a voxel remesh at 8 mm of the
     now closed surface (manifold, so it decimates cleanly) and a light second Taubin pass.
     Taubin smoothing is a volume preserving low-pass: it takes the stair-stepping off
     without thinning branches. Cached in AgentScripts/dead_trees/cache.
  2. game meshes: collapse-decimate the high mesh to LOD0 (<= 12k triangles), Smart UV
     with more texels for the lower trunk, LOD1 ~30 %, LOD2 ~8 %.
  3. bake from the high mesh onto a shared LOD atlas at 1K: tangent normal (shape plus bark
     relief as bump), albedo, and the mask (AO, roughness, metal) of the project's
     prop materials. The bark is the Poly Haven scan bark_brown_01, the bare pale wood
     where the bark fell off is rough_wood (both CC0), box-projected in object space so
     the fissures run along the trunk; no moss, no green.
  4. a variant from the same LODs and textures: one limb broken off (the outer part of
     the longest limb, measured along the surface from the roots), mirrored, rescaled.
  5. FBX in metres, Y up, pivot on the ground at the trunk axis: <name>_LOD0/1/2.

blender -b --python Tools/blender/props/dead_trees.py -- [oak|ash|all] [preview] [fresh]
  preview  also renders a control image (1600x900) to AgentScripts/dead_trees/
  fresh    rebuilds the cached high meshes
"""
import heapq
import json
import math
import os
import sys
import time
import urllib.request

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
RAW = os.path.join(ROOT, "AgentScripts", "trellis_raw")
WORK = os.path.join(ROOT, "AgentScripts", "dead_trees")
SCANS = os.path.join(WORK, "scans")
CACHE = os.path.join(WORK, "cache")
OUT = os.path.join(ROOT, "Assets", "_Project", "Models", "Props", "Generated", "dead_trees")
TEX = os.path.join(OUT, "textures")

SINK = 0.10          # the root flare reaches this far below the ground
VOXEL = 0.008        # metres, second remesh
LOD0_TRIS = 11600    # leaves room for the caps of the broken limb (limit 12,000)
LOD_RATIOS = (0.30, 0.08)
LOD2_VOXEL = 0.045    # metres: branches thinner than ~5 cm drop out of LOD2
TEX_SIZE = 1024

# Poly Haven CC0 scans (2K JPG): bark and the bare wood under it.
SCAN_SETS = {"bark_brown_01": 1.0, "rough_wood": 0.5}   # name -> metres per tile
SCAN_MAPS = ("diff", "nor_gl", "arm", "disp")

TREES = {
    "dead_oak": dict(
        height=8.0, octree=10, taubin=18,
        bark_tile=1.0, wood_tile=0.55, bare=0.34, streak=0.55, seed=11,
        variant=dict(name="dead_oak_b", height=6.6, mirror=True, limb=0.55),
    ),
    "dead_ash": dict(
        height=7.0, octree=10, taubin=16,
        bark_tile=0.75, wood_tile=0.5, bare=0.30, streak=0.3, seed=23,
        variant=dict(name="dead_ash_b", height=8.5, mirror=True, limb=0.55),
    ),
}


def log(*a):
    print("[dead_trees]", *a, flush=True)


def args():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


# ---------------------------------------------------------------- numpy mesh helpers

def mesh_arrays(ob):
    me = ob.data
    V = np.empty(len(me.vertices) * 3, np.float64)
    me.vertices.foreach_get("co", V)
    me.calc_loop_triangles()
    F = np.empty(len(me.loop_triangles) * 3, np.int64)
    me.loop_triangles.foreach_get("vertices", F)
    return V.reshape(-1, 3), F.reshape(-1, 3)


def new_mesh_object(name, V, F):
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(V))
    me.vertices.foreach_set("co", V.astype(np.float32).ravel())
    me.loops.add(F.size)
    me.loops.foreach_set("vertex_index", F.astype(np.int32).ravel())
    me.polygons.add(len(F))
    me.polygons.foreach_set("loop_start", np.arange(0, F.size, 3, dtype=np.int32))
    me.update(calc_edges=True)
    me.validate()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def components(n, F):
    """Label of the connected part of every vertex (pointer-jumping union of face edges)."""
    E = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    lab = np.arange(n)
    for _ in range(400):
        a, b = lab[E[:, 0]], lab[E[:, 1]]
        m = np.minimum(a, b)
        old = lab.copy()
        np.minimum.at(lab, a, m)
        np.minimum.at(lab, b, m)
        lab = lab[lab]
        lab = lab[lab]
        if np.array_equal(lab, old):
            break
    return lab


def keep_largest(V, F):
    lab = components(len(V), F)
    u, cnt = np.unique(lab, return_counts=True)
    big = u[np.argmax(cnt)]
    keepv = lab == big
    keepf = keepv[F[:, 0]]
    remap = -np.ones(len(V), np.int64)
    remap[keepv] = np.arange(keepv.sum())
    log(f"  parts {len(u)}, kept the largest: {keepv.sum()} of {len(V)} vertices")
    return V[keepv], remap[F[keepf]]


def taubin(V, F, iters, lam=0.5, mu=-0.53):
    """Taubin lambda/mu smoothing with the uniform Laplacian: removes the high-frequency
    voxel steps while (almost) keeping the volume, so thin branches do not melt."""
    E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), axis=1), axis=0)
    n = len(V)
    deg = np.bincount(E.ravel(), minlength=n).astype(np.float64)
    deg[deg == 0] = 1
    for _ in range(iters):
        for f in (lam, mu):
            S = np.empty_like(V)
            for k in range(3):
                S[:, k] = np.bincount(E[:, 0], V[E[:, 1], k], n) + np.bincount(E[:, 1], V[E[:, 0], k], n)
            V = V + f * (S / deg[:, None] - V)
    return V


# ---------------------------------------------------------------- blender helpers

def select_only(objs):
    objs = objs if isinstance(objs, (list, tuple)) else [objs]
    bpy.context.view_layer.update()
    for o in bpy.context.scene.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = objs[0]


def apply_modifier(ob, md):
    select_only(ob)
    bpy.ops.object.modifier_apply(modifier=md.name)


def triangles(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def decimate(ob, tris):
    now = triangles(ob)
    if now <= tris:
        return
    md = ob.modifiers.new("dec", "DECIMATE")
    md.ratio = tris / now
    md.use_collapse_triangulate = True
    apply_modifier(ob, md)


def copy_object(ob, name):
    c = ob.copy()
    c.data = ob.data.copy()
    c.name = c.data.name = name
    bpy.context.scene.collection.objects.link(c)
    return c


# ---------------------------------------------------------------- 1. high mesh

def build_high(key, p):
    cache = os.path.join(CACHE, f"{key}_high.npz")
    if os.path.exists(cache) and "fresh" not in args():
        d = np.load(cache)
        log(f"{key}: high mesh from cache, {len(d['F'])} triangles")
        return d["V"], d["F"], d["axis"]
    t0 = time.time()
    bpy.ops.wm.ply_import(filepath=os.path.join(RAW, key + ".ply"))
    raw = bpy.context.object
    V, F = mesh_arrays(raw)
    bpy.data.objects.remove(raw)
    V, F = keep_largest(V, F)

    # Metres: lowest root at -SINK, top at the tree's height.
    z0, z1 = V[:, 2].min(), V[:, 2].max()
    V = (V - [0, 0, z0]) * ((p["height"] + SINK) / (z1 - z0))
    V[:, 2] -= SINK
    # Trunk axis: centre of the trunk between 0.6 and 1.4 m, above the root flare.
    band = V[(V[:, 2] > 0.6) & (V[:, 2] < 1.4)]
    axis = band[:, :2].mean(0)
    V[:, :2] -= axis

    # Octree remesh (not voxel): the raw surface is open and non-manifold in places, which
    # makes the voxel remesher drop whole limbs; the octree one keeps them joined.
    ob = new_mesh_object(key + "_raw", V, F)
    md = ob.modifiers.new("rm", "REMESH")
    md.mode = "SMOOTH"
    md.octree_depth = p["octree"]
    md.scale = 0.99
    md.use_remove_disconnected = False
    apply_modifier(ob, md)
    V, F = mesh_arrays(ob)
    bpy.data.objects.remove(ob)
    log(f"  remeshed (octree depth {p['octree']}): {len(V)} vertices")
    V, F = keep_largest(V, F)
    V = taubin(V, F, p["taubin"])
    # The octree surface touches itself along some edges (four faces on one edge), which
    # stops the decimator; a fine voxel remesh of the now closed surface is manifold.
    ob = new_mesh_object(key + "_oct", V, F)
    md = ob.modifiers.new("rm", "REMESH")
    md.mode = "VOXEL"
    md.voxel_size = VOXEL
    md.adaptivity = 0.0
    apply_modifier(ob, md)
    V, F = mesh_arrays(ob)
    bpy.data.objects.remove(ob)
    V, F = keep_largest(V, F)
    V = taubin(V, F, 4)
    return finish_high(key, V, F, cache, t0)


def finish_high(key, V, F, cache, t0):
    # Pivot again on the smoothed trunk, ground at 0, lowest point at -SINK.
    band = V[(V[:, 2] > 0.6) & (V[:, 2] < 1.4)]
    axis = band[:, :2].mean(0)
    V[:, :2] -= axis
    V[:, 2] += -SINK - V[:, 2].min()
    os.makedirs(CACHE, exist_ok=True)
    np.savez(cache, V=V, F=F, axis=axis)
    log(f"{key}: high mesh {len(F)} triangles in {time.time() - t0:.0f} s")
    return V, F, axis


# ---------------------------------------------------------------- 2. game meshes

def uv_islands(bm, uvl):
    """Faces grouped into UV islands (faces sharing an edge with matching UVs)."""
    parent = {f.index: f.index for f in bm.faces}

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    for e in bm.edges:
        if len(e.link_faces) != 2:
            continue
        f0, f1 = e.link_faces
        ok = True
        for v in e.verts:
            u0 = next(l[uvl].uv for l in f0.loops if l.vert == v)
            u1 = next(l[uvl].uv for l in f1.loops if l.vert == v)
            if (u0 - u1).length > 1e-6:
                ok = False
                break
        if ok:
            parent[find(f0.index)] = find(f1.index)
    groups = {}
    for f in bm.faces:
        groups.setdefault(find(f.index), []).append(f)
    return list(groups.values())



def overlaps(me):
    """Sweep UV bounds, then apply separating axes to triangle interiors."""
    layer = me.uv_layers.active.data
    t = np.array([[layer[i].uv[:] for i in f.loop_indices] for f in me.polygons])
    lo, hi = t.min(1), t.max(1)
    pairs = []
    active = []
    for i in lo[:, 0].argsort():
        active = [j for j in active if hi[j, 0] > lo[i, 0]]
        pairs.extend((i, j) for j in active if hi[j, 1] > lo[i, 1] and hi[i, 1] > lo[j, 1])
        active.append(i)
    if not pairs:
        return set()
    a, b = np.array(pairs).T
    edges = np.roll(t, 1, axis=1) - t
    axes = np.concatenate((edges[a], edges[b]), axis=1)[:, :, ::-1] * [-1, 1]
    u, v = axes @ t[a].transpose(0, 2, 1), axes @ t[b].transpose(0, 2, 1)
    width = np.minimum(u.max(2), v.max(2)) - np.maximum(u.min(2), v.min(2))
    hit = (width > 1e-14).all(1)
    return set(a[hit]) | set(b[hit])


def unwrap(ob):
    """Smart UV Project (a decimated tree has no long smooth charts to unroll: angle-based
    unwraps of branch pieces fold over at every twig), packed tightly with concave shapes.
    The margin is 0.15% of each LOD rectangle and the bake extends 4 pixels."""
    select_only(ob)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.0, area_weight=0.0,
                             correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    # The lower trunk is seen from arm's length: give it more texels than the crown.
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.faces.ensure_lookup_table()
    uvl = bm.loops.layers.uv.active
    islands = uv_islands(bm, uvl)
    for isl in islands:
        z = sum(f.calc_center_median().z for f in isl) / len(isl)
        s = 1.0 + 0.6 * min(1.0, max(0.0, (3.2 - z) / 2.2))
        if s == 1.0:
            continue
        loops = [l for f in isl for l in f.loops]
        c = sum((l[uvl].uv for l in loops), Vector((0, 0))) / len(loops)
        for l in loops:
            l[uvl].uv = c + (l[uvl].uv - c) * s
    bm.to_mesh(ob.data)
    bm.free()
    # Smart projection sometimes folds at forks. Isolate both sides before packing.
    uv = ob.data.uv_layers.active.data
    for i in overlaps(ob.data):
        for j in ob.data.polygons[int(i)].loop_indices:
            uv[j].uv.x += 2
            uv[j].uv.y += i * 0.0001
    select_only(ob)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin=0.0015, margin_method="FRACTION", shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")
    me = ob.data
    me.calc_loop_triangles()
    uv = me.uv_layers.active.data
    area = 0.0
    for t in me.loop_triangles:
        a, b, c = (uv[i].uv for i in t.loops)
        area += abs((b - a).cross(c - a)) / 2
    log(f"  UV islands: {len(islands)}, atlas coverage {area * 100:.0f} %, overlap {len(overlaps(me))} faces")


def build_lods(key, V, F):
    high = new_mesh_object(key + "_high", V, F)
    # Close pinholes before simplification. Otherwise the decimator spends
    # most of the oak budget on tiny handles instead of branch silhouettes.
    shell = copy_object(high, "shell")
    md = shell.modifiers.new("seal", "REMESH")
    md.mode = "VOXEL"
    md.voxel_size = 0.020 if key == "dead_oak" else 0.013
    apply_modifier(shell, md)
    v, f = keep_largest(*mesh_arrays(shell))
    bpy.data.meshes.remove(shell.data)
    lod0 = new_mesh_object(key + "_LOD0", taubin(v, f, 6), f)
    decimate(lod0, 160000)
    decimate(lod0, LOD0_TRIS)
    # Simplify before generating UVs.
    lods = [lod0]
    for i, r in enumerate(LOD_RATIOS, 1):
        if i < len(LOD_RATIOS):
            lo = copy_object(lod0, f"{key}_LOD{i}")
        else:
            # The decimator cannot go below ~3k triangles without closing the thin
            # branches; the farthest level is rebuilt from a coarse remesh that drops them.
            lo = copy_object(high, f"{key}_LOD{i}")
            md = lo.modifiers.new("rm", "REMESH")
            md.mode = "VOXEL"
            md.voxel_size = LOD2_VOXEL
            md.adaptivity = 0.0
            apply_modifier(lo, md)
            v, f = keep_largest(*mesh_arrays(lo))
            bpy.data.meshes.remove(lo.data)
            lo = new_mesh_object(f"{key}_LOD{i}", v, f)
            decimate(lo, 60000)
        decimate(lo, int(triangles(lod0) * r))
        lods.append(lo)
    # Each LOD gets independent charts in the same atlas. Bake all three at once.
    for i, lo in enumerate(lods):
        for face in lo.data.polygons:
            face.use_smooth = True
        z = [v.co.z for v in lo.data.vertices]
        base = min(z)
        scale = (TREES[key]["height"] + SINK) / (max(z) - base)
        for v in lo.data.vertices:
            v.co.z = (v.co.z - base) * scale - SINK
        unwrap(lo)
        left, bottom, size, sy = ((0, 0, .80, 1), (.80, 0, .20, .55), (.80, .56, .16, .43))[i]
        for loop in lo.data.uv_layers.active.data:
            x, y = loop.uv
            loop.uv = (left + x * size, bottom + y * sy)
        assert not overlaps(lo.data)
    return high, lods


# ---------------------------------------------------------------- 3. materials and bake

def ensure_scans():
    os.makedirs(SCANS, exist_ok=True)
    for name in SCAN_SETS:
        for m in SCAN_MAPS:
            path = os.path.join(SCANS, f"{name}_{m}_2k.jpg")
            if os.path.exists(path):
                continue
            url = f"https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/{name}/{name}_{m}_2k.jpg"
            log("download", url)
            req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"})
            with urllib.request.urlopen(req) as r, open(path, "wb") as f:
                f.write(r.read())


def scan_image(name, m):
    img = bpy.data.images.load(os.path.join(SCANS, f"{name}_{m}_2k.jpg"), check_existing=True)
    if m != "diff":
        img.colorspace_settings.name = "Non-Color"
    return img


class Nodes:
    def __init__(self, mat):
        mat.use_nodes = True
        self.nt = mat.node_tree
        self.nt.nodes.clear()

    def n(self, kind, **props):
        node = self.nt.nodes.new(kind)
        for k, v in props.items():
            setattr(node, k, v)
        return node

    def link(self, a, b):
        self.nt.links.new(a, b)

    def math(self, op, a, b=None, clamp=False):
        node = self.n("ShaderNodeMath", operation=op, use_clamp=clamp)
        for i, x in enumerate((a, b)):
            if x is None:
                continue
            if isinstance(x, (int, float)):
                node.inputs[i].default_value = x
            else:
                self.link(x, node.inputs[i])
        return node.outputs[0]

    def mix(self, fac, a, b, rgba=True):
        node = self.n("ShaderNodeMix", data_type="RGBA" if rgba else "FLOAT")
        self.link(fac, node.inputs[0])
        ia, ib = (6, 7) if rgba else (2, 3)
        self.link(a, node.inputs[ia])
        self.link(b, node.inputs[ib])
        return node.outputs[2] if rgba else node.outputs[0]


def surface_material(key, p):
    """The high mesh's surface: bark with patches of bare wood, box-projected in object
    space. Returns the material and its outputs (albedo, data, bump normal) so the
    bake can route each one to the Material Output in turn."""
    mat = bpy.data.materials.new(key + "_surface")
    N = Nodes(mat)
    tc = N.n("ShaderNodeTexCoord")
    obj = tc.outputs["Object"]

    def projected(name, tile, m, offset):
        mp = N.n("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (1 / tile, 1 / tile, 1 / tile)
        mp.inputs["Location"].default_value = offset
        N.link(obj, mp.inputs["Vector"])
        t = N.n("ShaderNodeTexImage", projection="BOX", projection_blend=0.35, interpolation="Cubic")
        t.image = scan_image(name, m)
        N.link(mp.outputs[0], t.inputs["Vector"])
        return t

    s = p["seed"]
    bark = {m: projected("bark_brown_01", p["bark_tile"], m, (0.13 * s, 0.07 * s, 0.0)) for m in SCAN_MAPS}
    wood = {m: projected("rough_wood", p["wood_tile"], m, (0.31 * s, 0.17 * s, 0.0)) for m in SCAN_MAPS}

    # Bare-wood mask: noise stretched along the trunk (bark falls off in long strips),
    # more of it higher up, with a ragged edge from the bark's own relief.
    mp = N.n("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1.0, 1.0, p["streak"])
    mp.inputs["Location"].default_value = (5.3 * s, 2.1 * s, 0.7 * s)
    N.link(obj, mp.inputs["Vector"])
    nz = N.n("ShaderNodeTexNoise", noise_dimensions="3D")
    nz.inputs["Scale"].default_value = 0.85
    nz.inputs["Detail"].default_value = 5.0
    nz.inputs["Roughness"].default_value = 0.55
    N.link(mp.outputs[0], nz.inputs["Vector"])
    sep = N.n("ShaderNodeSeparateXYZ")
    N.link(obj, sep.inputs[0])
    x = N.math("ADD", nz.outputs["Fac"], N.math("MULTIPLY", sep.outputs[2], 0.022))
    x = N.math("ADD", x, N.math("MULTIPLY", bark["disp"].outputs["Color"], 0.12))
    thr = 0.5 + (0.5 - p["bare"]) * 0.42
    mask = N.math("MULTIPLY", N.math("SUBTRACT", x, thr), 14.0, clamp=True)

    # Dry, a little paler and greyer than the scans; bare wood pale silver-brown.
    bark_col = N.n("ShaderNodeHueSaturation")
    bark_col.inputs["Saturation"].default_value = 0.55
    bark_col.inputs["Value"].default_value = 1.08
    N.link(bark["diff"].outputs["Color"], bark_col.inputs["Color"])
    wood_col = N.n("ShaderNodeHueSaturation")
    wood_col.inputs["Saturation"].default_value = 0.35
    wood_col.inputs["Value"].default_value = 1.55
    N.link(wood["diff"].outputs["Color"], wood_col.inputs["Color"])
    albedo = N.mix(mask, bark_col.outputs[0], wood_col.outputs[0])

    def channel(img, i):
        sp = N.n("ShaderNodeSeparateColor")
        N.link(img.outputs["Color"], sp.inputs[0])
        return sp.outputs[i]
    ao = N.mix(mask, channel(bark["arm"], 0), channel(wood["arm"], 0), rgba=False)
    rough = N.mix(mask, channel(bark["arm"], 1), channel(wood["arm"], 1), rgba=False)
    data = N.n("ShaderNodeCombineColor")
    N.link(ao, data.inputs[0])
    N.link(rough, data.inputs[1])
    data.inputs[2].default_value = 0.0

    # Relief: the scan's height, and the bark standing ~6 mm proud of the bare wood.
    h_bark = N.math("ADD", N.math("MULTIPLY", bark["disp"].outputs["Color"], 1.0), 0.6)
    h_wood = N.math("MULTIPLY", wood["disp"].outputs["Color"], 0.35)
    height = N.mix(mask, h_bark, h_wood, rgba=False)
    bump = N.n("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 1.0
    bump.inputs["Distance"].default_value = 0.012
    N.link(height, bump.inputs["Height"])

    bsdf = N.n("ShaderNodeBsdfPrincipled")
    N.link(albedo, bsdf.inputs["Base Color"])
    N.link(bump.outputs["Normal"], bsdf.inputs["Normal"])
    emit = N.n("ShaderNodeEmission")
    out = N.n("ShaderNodeOutputMaterial")
    return mat, dict(N=N, bsdf=bsdf, emit=emit, out=out, albedo=albedo, data=data.outputs[0])


def route(s, what):
    N = s["N"]
    for l in list(s["out"].inputs["Surface"].links):
        N.nt.links.remove(l)
    for l in list(s["emit"].inputs["Color"].links):
        N.nt.links.remove(l)
    if what == "normal":
        N.link(s["bsdf"].outputs[0], s["out"].inputs["Surface"])
    else:
        N.link(s[what], s["emit"].inputs["Color"])
        N.link(s["emit"].outputs[0], s["out"].inputs["Surface"])


def bake(key, p, high, lod0):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.render.bake.use_selected_to_active = True
    sc.render.bake.use_cage = False
    sc.render.bake.cage_extrusion = 0.05
    sc.render.bake.max_ray_distance = 0.12
    sc.render.bake.margin = 4
    sc.render.bake.margin_type = "EXTEND"
    sc.render.bake.use_clear = True

    surf, s = surface_material(key, p)
    high.data.materials.clear()
    high.data.materials.append(surf)
    for poly in high.data.polygons:
        poly.use_smooth = True

    target = bpy.data.materials.new(key)
    T = Nodes(target)
    img_node = T.n("ShaderNodeTexImage")
    T.nt.nodes.active = img_node
    lod0.data.materials.clear()
    lod0.data.materials.append(target)

    def run(kind, name, data, samples, what=None):
        img = bpy.data.images.new(name, TEX_SIZE, TEX_SIZE, alpha=False, float_buffer=True, is_data=data)
        img_node.image = img
        if what:
            route(s, what)
        sc.cycles.samples = samples
        select_only([lod0, high])
        bpy.context.view_layer.objects.active = lod0
        t0 = time.time()
        bpy.ops.object.bake(type=kind, use_selected_to_active=True, margin=4,
                            cage_extrusion=0.05, max_ray_distance=0.12)
        log(f"  bake {name}: {time.time() - t0:.0f} s")
        return np.array(img.pixels[:], np.float32).reshape(TEX_SIZE, TEX_SIZE, 4)

    normal = run("NORMAL", key + "_n", True, 4, "normal")
    albedo = run("EMIT", key + "_a", False, 2, "albedo")
    data = run("EMIT", key + "_d", True, 2, "data")
    sc.world = sc.world or bpy.data.worlds.new("w")
    sc.world.light_settings.distance = 0.7
    occ = run("AO", key + "_o", True, 32)

    os.makedirs(TEX, exist_ok=True)
    arm = np.zeros_like(data)
    arm[..., 0] = data[..., 0] * (0.25 + 0.75 * occ[..., 0])
    arm[..., 1] = data[..., 1]
    arm[..., 2] = 0.0
    arm[..., 3] = 1.0
    albedo[..., :3] *= (0.55 + 0.45 * occ[..., :1])   # a little cavity darkening in the colour too
    paths = {}
    for m, px, data_map in (("diff", albedo, False), ("nor_gl", normal, True), ("arm", arm, True)):
        img = bpy.data.images.new(f"{key}_{m}_1k", TEX_SIZE, TEX_SIZE, alpha=False, is_data=data_map)
        px = px.copy()
        px[..., 3] = 1.0
        img.pixels.foreach_set(np.clip(px, 0, 1).ravel())
        img.filepath_raw = os.path.join(TEX, f"{key}_{m}_1k.png")
        img.file_format = "PNG"
        img.save()
        paths[m] = img.filepath_raw
    lum = (albedo[..., :3] @ np.array([0.2126, 0.7152, 0.0722])).mean()
    log(f"  textures written, mean linear albedo luminance {lum:.3f}")
    return paths


# ---------------------------------------------------------------- 4. variant

def geodesic_from_roots(bm):
    """Distance along the edges from the lowest ring of the trunk."""
    INF = float("inf")
    dist = {v.index: INF for v in bm.verts}
    heap = []
    for v in bm.verts:
        if v.co.z < 0.25 and Vector((v.co.x, v.co.y)).length < 1.2:
            dist[v.index] = 0.0
            heap.append((0.0, v.index))
    heapq.heapify(heap)
    bm.verts.ensure_lookup_table()
    while heap:
        d, i = heapq.heappop(heap)
        if d > dist[i]:
            continue
        v = bm.verts[i]
        for e in v.link_edges:
            o = e.other_vert(v)
            nd = d + e.calc_length()
            if nd < dist[o.index]:
                dist[o.index] = nd
                heapq.heappush(heap, (nd, o.index))
    return dist


def limb_to_remove(lod0, fraction):
    """Face centres of a side limb to break off: starting from the branch tips farthest
    from the roots (measured along the surface), the connected region beyond fraction *
    (tip distance), taking the first that holds 4-15 % of the faces, stays above 2 m and
    does not reach the crown's top (so the leader keeps the tree's height)."""
    bm = bmesh.new()
    bm.from_mesh(lod0.data)
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    dist = geodesic_from_roots(bm)
    finite = {i: d for i, d in dist.items() if d < float("inf")}
    top = max(bm.verts, key=lambda v: v.co.z).index
    tips = [i for i, d in finite.items()
            if all(finite.get(e.other_vert(bm.verts[i]).index, 0) <= d for e in bm.verts[i].link_edges)]
    tips.sort(key=finite.get, reverse=True)
    nf = len(bm.faces)
    for tip in tips:
        for frac in (fraction, fraction + 0.1, fraction - 0.1):
            cut = finite[tip] * frac
            region = {tip}
            stack = [tip]
            while stack:
                v = bm.verts[stack.pop()]
                for e in v.link_edges:
                    o = e.other_vert(v)
                    if o.index not in region and finite.get(o.index, 0) > cut:
                        region.add(o.index)
                        stack.append(o.index)
            faces = [f for f in bm.faces if all(v.index in region for v in f.verts)]
            if top in region or not 0.04 * nf <= len(faces) <= 0.15 * nf:
                continue
            if min(v.co.z for f in faces for v in f.verts) < 2.0:
                continue
            gone = [f.calc_center_median().copy() for f in faces]
            fs = set(f.index for f in faces)
            keep = [f.calc_center_median().copy() for f in bm.faces if f.index not in fs]
            log(f"  limb: tip {finite[tip]:.1f} m along the wood, cut at {cut:.1f} m, {len(gone)} of {nf} faces")
            bm.free()
            return gone, keep
    bm.free()
    raise RuntimeError("no limb fits the rules")


def break_limb(ob, gone, keep, seed):
    kd = KDTree(len(gone) + len(keep))
    for i, c in enumerate(gone):
        kd.insert(c, i)
    for i, c in enumerate(keep):
        kd.insert(c, len(gone) + i)
    kd.balance()
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    uvl = bm.loops.layers.uv.active
    dead = [f for f in bm.faces if kd.find(f.calc_center_median())[1] < len(gone)]
    patches = [[l[uvl].uv.copy() for l in f.loops] for f in dead]
    patches.sort(key=lambda t: abs((t[1]-t[0]).cross(t[2]-t[0])))
    bmesh.ops.delete(bm, geom=dead, context="FACES")
    # A coarse cut can leave two boundary loops meeting at just one vertex.
    # Open that pinch before filling so each stump has a simple rim.
    while True:
        pinches = [v for v in bm.verts if sum(e.is_boundary for e in v.link_edges) > 2]
        if not pinches:
            break
        bmesh.ops.delete(bm, geom=pinches, context="VERTS")
    # Drop anything left hanging, then close the stumps with a splintered point.
    bm.verts.ensure_lookup_table()
    seen, parts = set(), []
    for v in bm.verts:
        if v.index in seen:
            continue
        part, stack = [], [v]
        seen.add(v.index)
        while stack:
            a = stack.pop()
            part.append(a)
            for e in a.link_edges:
                o = e.other_vert(a)
                if o.index not in seen:
                    seen.add(o.index)
                    stack.append(o)
        parts.append(part)
    parts.sort(key=len, reverse=True)
    for part in parts[1:]:
        bmesh.ops.delete(bm, geom=part, context="VERTS")
    edges = [e for e in bm.edges if e.is_boundary]
    # Follow the rim explicitly: holes_fill can skip non-planar loops.
    remaining = set(edges)
    caps = []
    for edge in edges:
        if edge not in remaining:
            continue
        remaining.remove(edge)
        rim = list(edge.verts)
        while rim[-1] != rim[0]:
            nxt = next(e for e in rim[-1].link_edges if e in remaining)
            remaining.remove(nxt)
            rim.append(nxt.other_vert(rim[-1]))
        cap = bm.faces.new(rim[:-1])
        cap.normal_update()
        caps.append(cap)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    rnd = np.random.default_rng(seed)
    for f in caps:
        if len(f.verts) < 3:
            continue
        n = f.normal.copy()
        rim = [v.co.copy() for v in f.verts]
        c = sum(rim, Vector()) / len(rim)
        r = sum((v - c).length for v in rim) / len(rim)
        poked = bmesh.ops.poke(bm, faces=[f])
        # Reuse disjoint patches vacated by the missing limb.
        for cap in poked["faces"]:
            for loop, uv in zip(cap.loops, patches.pop()):
                loop[uvl].uv = uv
        for v in poked["verts"]:
            v.co = c + n * r * rnd.uniform(0.5, 1.1) + Vector(rnd.uniform(-0.25, 0.25, 3)) * r
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    assert all(e.is_manifold for e in bm.edges), ob.name
    bm.to_mesh(ob.data)
    bm.free()
    for poly in ob.data.polygons:
        poly.use_smooth = True


def make_variant(key, p, lods):
    v = p["variant"]
    gone, keep = limb_to_remove(lods[0], v["limb"])
    out = []
    for i, lo in enumerate(lods):
        c = copy_object(lo, f"{v['name']}_LOD{i}")
        break_limb(c, gone, keep, p["seed"] + i)
        # Rescale about the pivot so the top stands at the new height, root flare still -SINK.
        top = max(vv.co.z for vv in lods[0].data.vertices)
        s = v["height"] / top
        M = Matrix.Diagonal(Vector((-s if v["mirror"] else s, s, s, 1.0)))
        c.data.transform(M)
        if v["mirror"]:
            c.data.flip_normals()
        zmin = min(vv.co.z for vv in c.data.vertices)
        c.data.transform(Matrix.Translation((0, 0, -SINK - zmin)))
        c.data.update()
        out.append(c)
    return out


# ---------------------------------------------------------------- 5. export and report

def export(objs, name, material_name):
    path = os.path.join(OUT, name + ".fbx")
    os.makedirs(OUT, exist_ok=True)
    mat = bpy.data.materials.get(material_name) or bpy.data.materials.new(material_name)
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(mat)
    select_only(objs)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", use_mesh_modifiers=True, use_tspace=False,
                             use_triangles=True, path_mode="RELATIVE", add_leaf_bones=False, bake_anim=False)
    log(f"EXPORT {path}")
    return path


def measure(lods):
    vs = np.array([v.co[:] for v in lods[0].data.vertices])
    trunk = vs[(vs[:, 2] > 0.8) & (vs[:, 2] < 1.2)]
    r = np.hypot(trunk[:, 0], trunk[:, 1])
    return dict(
        height=round(float(vs[:, 2].max()), 2),
        bottom=round(float(vs[:, 2].min()), 3),
        crown=[round(float(x), 2) for x in (vs[:, 0].max() - vs[:, 0].min(), vs[:, 1].max() - vs[:, 1].min())],
        trunk_radius_1m=round(float(np.percentile(r, 70)), 2),
        tris=[triangles(o) for o in lods],
    )


# ---------------------------------------------------------------- preview

def preview(key, sets, textures):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 12
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 1600, 900
    sc.view_settings.view_transform = "AgX"
    world = bpy.data.worlds.new("sky")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.44, 0.46, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    sc.world = world
    mat = bpy.data.materials.new(key + "_preview")
    N = Nodes(mat)

    def img(m, data):
        t = N.n("ShaderNodeTexImage")
        t.image = bpy.data.images.load(textures[m], check_existing=True)
        if data:
            t.image.colorspace_settings.name = "Non-Color"
        return t
    d, nm, arm = img("diff", False), img("nor_gl", True), img("arm", True)
    sp = N.n("ShaderNodeSeparateColor")
    N.link(arm.outputs["Color"], sp.inputs[0])
    bsdf = N.n("ShaderNodeBsdfPrincipled")
    N.link(d.outputs["Color"], bsdf.inputs["Base Color"])
    N.link(sp.outputs[1], bsdf.inputs["Roughness"])
    nmap = N.n("ShaderNodeNormalMap")
    N.link(nm.outputs["Color"], nmap.inputs["Color"])
    N.link(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    out = N.n("ShaderNodeOutputMaterial")
    N.link(bsdf.outputs[0], out.inputs["Surface"])

    for o in bpy.context.scene.objects:
        o.hide_render = True
    for i, lods in enumerate(sets):
        o = lods[0]
        o.hide_render = False
        o.data.materials.clear()
        o.data.materials.append(mat)
        o.location = (i * 8.5 - 4.25 * (len(sets) - 1), i * 2.0, 0)
    bpy.ops.mesh.primitive_plane_add(size=80, location=(0, 0, 0))
    ground = bpy.context.active_object
    gm = bpy.data.materials.new("ground")
    gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.09, 0.08, 0.07, 1)
    ground.data.materials.append(gm)
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 3.2
    sun.data.angle = math.radians(3)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = 35
    sc.collection.objects.link(cam)
    target = Vector((0, 1.0, 4.1))
    d = Vector((0.55, -1.25, 0.12)).normalized()
    cam.location = target + d * 17.5
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    # Low afternoon sun over the camera's shoulder.
    to_sun = Vector((d.x + 0.6, d.y, 0.75)).normalized()
    sun.rotation_euler = (-to_sun).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(sun)
    sc.render.filepath = os.path.join(WORK, f"preview_{key}.png")
    bpy.ops.render.render(write_still=True)
    log("PREVIEW", sc.render.filepath)


# ---------------------------------------------------------------- main

def build(key):
    p = TREES[key]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ensure_scans()
    V, F, _ = build_high(key, p)
    high, lods = build_lods(key, V, F)
    copies = [copy_object(o, "target") for o in lods]
    select_only(copies)
    bpy.ops.object.join()
    textures = bake(key, p, high, copies[0])
    bpy.data.objects.remove(copies[0])
    variant = make_variant(key, p, lods)
    for ob in lods + variant:
        assert not overlaps(ob.data), ob.name
        assert triangles(ob) <= 12000, ob.name
        v, f = mesh_arrays(ob)
        assert len(np.unique(components(len(v), f))) == 1, ob.name
    export(lods, key, key)
    export(variant, p["variant"]["name"], key)
    stats = {key: measure(lods), p["variant"]["name"]: measure(variant)}
    for name, st in stats.items():
        log(f"STATS {name}: {json.dumps(st)}")
    path = os.path.join(WORK, "stats.json")
    allstats = json.load(open(path)) if os.path.exists(path) else {}
    allstats.update(stats)
    json.dump(allstats, open(path, "w"), indent=1)
    if "preview" in args():
        high.hide_render = True
        preview(key, [lods, variant], textures)


if __name__ == "__main__":
    which = [a for a in args() if a in ("oak", "ash", "all")]
    which = which[0] if which else "all"
    keys = ["dead_oak", "dead_ash"] if which == "all" else ["dead_" + which]
    for k in keys:
        build(k)
