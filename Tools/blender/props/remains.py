"""Remains of earlier wanderers and the trader's hand: three raw TRELLIS.2 shapes made into
game props.

Inputs (git-ignored): AgentScripts/trellis_raw/{skeleton,seated,trader_hand}.ply, generated
locally with TRELLIS.2 from Tools/trellis/inputs/<same name>.png. Each raw mesh is shape only
(no UVs, no colour), height 1, Z up, front towards -Y for the two bodies; the arm lies along
+Y (fingertips) with the palm towards +X, which is where the picture's camera was. The
surface carries voxel steps about 1/512 of the height apart.

Per model:
1. Shape. Loose fragments go (only islands of at least MIN_ISLAND of the largest one stay).
   The raw surface is not manifold and many thin parts are open sheets, so after it is turned,
   scaled and moved to its pivot (see SPECS) it is thickened by 2.4-4 mm and rebuilt from a
   voxel grid (1.4-2.5 mm) as one closed surface, which also closes most pinholes. The steps are then removed with
   Taubin smoothing (a shrink step and an inflate step per pass, so the volume stays and ribs
   and fingers keep their thickness) and the result is reduced to a dense bake source.
2. Surface classes. The seated remains and the hand have two materials in one texture
   (bone/rag, skin/sleeve). The class comes from the source picture: every vertex facing
   the picture's camera takes the colour of its pixel (grey low-saturation cloth, dark wool),
   the others take the class of the nearest facing one, then the mask is blurred over the
   surface. The picture is used for this mask only, never as a texture.
3. Game meshes. Collapse decimation gives LOD0 (budget in SPECS), LOD1 (30 %) and LOD2 (8 %),
   named <name>_LOD0..2. The bodies have independent UV islands for every level in one
   atlas. The hand keeps the UVs of LOD0.
4. Textures, 1K, the prop layout: <name>_diff (sRGB), <name>_nor_gl (OpenGL tangent space),
   <name>_arm (R ambient occlusion, G roughness, B metal = 0). A procedural material on the
   dense mesh is baked onto the atlas. Bone: old yellow-brown with mottling, pores in the bump,
   dark stains, dirt (CC0 scan Brown Mud 03, Poly Haven) in the recesses and where it touches
   the ground. Cloth: the CC0 scan Hessian 230 (Poly Haven), dark and rotten. Skin: pale grey
   with dirt in the creases and at the nails. Sleeve: the hessian weave as dark wool.
5. Export to Assets/_Project/Models/Props/Generated/{remains,trader_hand}/<name>.fbx in
   metres (Blender -Y becomes Unity +Z), one control render per model (960x540, two views) to
   the scratch folder (PROPS_SCRATCH or %TEMP%/labyrinth_props).

blender -b --python Tools/blender/props/remains.py -- [skeleton] [seated] [hand] [norender]
"""
import math
import os
import sys
import time
import urllib.request

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from proplib import PROPS, ROOT, SCRATCH, args, select_only, triangles  # noqa: E402

RAW = os.path.join(ROOT, "AgentScripts", "trellis_raw")
INPUTS = os.path.join(ROOT, "Tools", "trellis", "inputs")
SCANS = os.path.join(ROOT, "AgentScripts", "claude13_scans")
GENERATED = os.path.join(PROPS, "Generated")
TEX = 1024
MIN_ISLAND = 0.004
SCAN_URL = "https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/{0}/{0}_{1}_1k.jpg"
SCAN_SETS = ("hessian_230", "brown_mud_03")


def log(*a):
    print("REMAINS", *a, flush=True)


def lin(r, g, b):
    """sRGB 0..255 -> linear RGBA."""
    def f(v):
        v /= 255.0
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1.0)


# ---------------------------------------------------------------- model specs
#
# rot: 3x3 matrix applied to the raw coordinates (after smoothing), scale: uniform factor,
# pivot(p): returns the point (in the turned and scaled frame) that becomes the origin.

def rot_x(deg):
    return np.array(Matrix.Rotation(math.radians(deg), 3, "X"))


def rot_y(deg):
    return np.array(Matrix.Rotation(math.radians(deg), 3, "Y"))


def rot_z(deg):
    return np.array(Matrix.Rotation(math.radians(deg), 3, "Z"))


SPECS = {
    "skeleton": dict(
        name="remains_skeleton", folder="remains", ply="skeleton", picture="skeleton",
        lod0=15000, high=900000, voxel=0.0025, shell=0.004, speck=0.012, smooth=12, cam="-y", classes=None,
        cage=0.008, ray=0.02, sink=0.015, view="lying"),
    "seated": dict(
        name="remains_seated", folder="remains", ply="seated", picture="seated",
        lod0=15000, high=900000, voxel=0.0025, shell=0.004, speck=0.015, smooth=12, cam="-y", classes="cloth",
        cage=0.008, ray=0.02, sink=0.01, view="seated"),
    "hand": dict(
        name="trader_hand", folder="trader_hand", ply="trader_hand", picture="trader_hand",
        lod0=10000, high=600000, voxel=0.0014, shell=0.0024, speck=0.01, smooth=12, cam="+x", classes="sleeve",
        cage=0.004, ray=0.01, sink=0.0, view="hand"),
}


# ---------------------------------------------------------------- raw mesh in numpy

def load_raw(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.ply_import(filepath=os.path.join(RAW, name + ".ply"))
    ob = bpy.context.object
    me = ob.data
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3).astype(np.float64) @ np.array(ob.matrix_world)[:3, :3].T
    tot = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_total", tot)
    assert (tot == 3).all(), "raw mesh is not all triangles"
    F = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", F)
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(me)
    return co, F.reshape(-1, 3)


def edges_of(F):
    e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    e.sort(axis=1)
    key = e[:, 0].astype(np.int64) << 32 | e[:, 1].astype(np.int64)
    key = np.unique(key)
    return np.stack([(key >> 32).astype(np.int64), (key & 0xFFFFFFFF).astype(np.int64)], 1)


def components(n, E):
    """Connected component label per vertex (hooking and pointer jumping)."""
    parent = np.arange(n)
    i, j = E[:, 0], E[:, 1]
    while True:
        pi, pj = parent[i], parent[j]
        if (pi == pj).all():
            return parent
        lo, hi = np.minimum(pi, pj), np.maximum(pi, pj)
        np.minimum.at(parent, hi, lo)
        while True:
            pp = parent[parent]
            if (pp == parent).all():
                break
            parent = pp


def keep_islands(co, F, min_size=None):
    """Drop loose fragments. Raw mesh: islands smaller than MIN_ISLAND of the largest go.
    Remeshed (closed) surface, min_size given: an island stays if it encloses volume (inner
    bubbles have negative volume) and its bounding box is at least min_size across."""
    E = edges_of(F)
    lab = components(len(co), E)
    size = np.bincount(lab, minlength=len(co))
    if min_size is None:
        keep_lab = size >= size.max() * MIN_ISLAND
    else:
        a, b, c = co[F[:, 0]], co[F[:, 1]], co[F[:, 2]]
        vol = np.bincount(lab[F[:, 0]], np.einsum("ij,ij->i", a, np.cross(b, c)) / 6.0, len(co))
        lo = np.full((len(co), 3), np.inf)
        hi = np.full((len(co), 3), -np.inf)
        for k in range(3):
            np.minimum.at(lo[:, k], lab, co[:, k])
            np.maximum.at(hi[:, k], lab, co[:, k])
        diag = np.linalg.norm(hi - lo, axis=1)
        keep_lab = (size > 0) & (vol > 0) & (diag >= min_size)
        log(f"remeshed islands: {int((size > 0).sum())}, inner bubbles {int(((size > 0) & (vol <= 0)).sum())}, "
            f"specks under {min_size * 100:.1f} cm {int(((size > 0) & (vol > 0) & (diag < min_size)).sum())}")
    keep = keep_lab[lab]
    kept = np.unique(lab[keep])
    log(f"islands {len(np.unique(lab))}, kept {len(kept)} (sizes {sorted(size[kept].tolist(), reverse=True)[:6]}), "
        f"dropped {int((~keep).sum())} vertices")
    remap = -np.ones(len(co), np.int64)
    remap[keep] = np.arange(keep.sum())
    F2 = remap[F]
    F2 = F2[(F2 >= 0).all(1)]
    return co[keep], F2


def taubin(co, E, passes, lam=0.5, mu=-0.53):
    """Volume-keeping smoothing: one shrinking and one inflating umbrella step per pass."""
    n = len(co)
    i, j = E[:, 0], E[:, 1]
    deg = (np.bincount(i, minlength=n) + np.bincount(j, minlength=n)).astype(np.float64)
    deg[deg == 0] = 1
    co = co.copy()
    for _ in range(passes):
        for f in (lam, mu):
            avg = np.empty_like(co)
            for a in range(3):
                avg[:, a] = np.bincount(i, co[j, a], n) + np.bincount(j, co[i, a], n)
            avg /= deg[:, None]
            co += f * (avg - co)
    return co


def step_measure(co, F):
    """Area share of faces whose normal lies within 8 degrees of a coordinate axis: about 3 %
    for a smooth organic surface, much more for a voxel-stepped one."""
    a, b, c = co[F[:, 0]], co[F[:, 1]], co[F[:, 2]]
    n = np.cross(b - a, c - a)
    area = np.linalg.norm(n, axis=1)
    nn = n / np.maximum(area, 1e-12)[:, None]
    axial = np.abs(nn).max(1) > math.cos(math.radians(8))
    return float((area * axial).sum() / area.sum())


def mesh_from(name, V, F):
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(V))
    me.vertices.foreach_set("co", V.astype(np.float32).ravel())
    me.loops.add(F.size)
    me.loops.foreach_set("vertex_index", F.astype(np.int32).ravel())
    me.polygons.add(len(F))
    me.polygons.foreach_set("loop_start", np.arange(0, F.size, 3, dtype=np.int32))
    me.update(calc_edges=True)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def verts_of(ob):
    co = np.empty(len(ob.data.vertices) * 3, np.float32)
    ob.data.vertices.foreach_get("co", co)
    return co.reshape(-1, 3).astype(np.float64)


def decimate_to(ob, tris):
    if triangles(ob) <= tris:
        return
    md = ob.modifiers.new("dec", "DECIMATE")
    md.ratio = tris / triangles(ob)
    md.use_collapse_triangulate = True
    select_only(ob)
    bpy.ops.object.modifier_apply(modifier=md.name)


# ---------------------------------------------------------------- placing each model

def place(key, co):
    """Turn, scale and move the smoothed raw points; returns (points, 4x4 raw->final)."""
    if key == "skeleton":
        # Standing, face towards -Y -> lying on its back, face up, head towards Blender -Y
        # (Unity +Z). Length 1.75 m. Pivot on the ground under the pelvis (raw z = 0.075,
        # measured on the picture: crest of the ilium to the ischium).
        R = rot_z(180) @ rot_x(-90)
        s = 1.75 / (co[:, 2].max() - co[:, 2].min())
        p = (co @ R.T) * s
        pelvis = (R @ np.array([0.0, 0.0, 0.075])) * s
        piv = np.array([0.0, pelvis[1], p[:, 2].min() + SPECS[key]["sink"]])
    elif key == "seated":
        # Already upright, front towards -Y, the wall behind at +Y. Sitting height 0.9 m.
        # Pivot on the ground at the back: the rearmost point of the body is the wall plane.
        R = np.eye(3)
        s = 0.9 / (co[:, 2].max() - co[:, 2].min())
        p = co * s
        torso = p[(p[:, 2] > p[:, 2].min() + 0.25) & (p[:, 2] < p[:, 2].min() + 0.6)]
        piv = np.array([0.5 * (p[:, 0].min() + p[:, 0].max()), torso[:, 1].max(), p[:, 2].min() + SPECS[key]["sink"]])
        for lo, hi in ((0.05, 0.25), (0.25, 0.45), (0.45, 0.65), (0.65, 0.9)):
            band = p[(p[:, 2] - p[:, 2].min() > lo) & (p[:, 2] - p[:, 2].min() < hi)]
            log(f"seated back at {lo:.2f}-{hi:.2f} m: {piv[1] - band[:, 1].max():.3f} m from the wall")
    else:
        # The arm lies along +Y (fingertips) with the palm towards +X. Turn about Y so the
        # palm normal (thinnest direction of the palm, thumb left out) points up, then about Z
        # so the fingers point to Blender -Y (Unity +Z). Elbow (centre of the sleeve's end)
        # at the origin, 0.55 m from the elbow to the fingertips.
        palm = co[(co[:, 1] > 0.1) & (co[:, 1] < 0.26) & (co[:, 2] < 0.05)]
        c = palm - palm.mean(0)
        w, v = np.linalg.eigh(c.T @ c)
        n = v[:, 0]
        if n[0] < 0:
            n = -n
        ang = math.degrees(math.atan2(n[0], n[2]))  # angle from +Z towards +X, about Y
        log(f"palm normal {np.round(n, 3)}, turning {ang:.1f} deg about Y")
        R = rot_z(180) @ rot_y(-ang)
        y0 = co[:, 1].min()
        end = co[co[:, 1] < y0 + 0.02]
        elbow = np.array([end[:, 0].mean(), y0, end[:, 2].mean()])
        s = 0.55 / (co[:, 1].max() - y0)
        p = (co @ R.T) * s
        piv = (R @ elbow) * s
    M = Matrix.Translation(Vector(-piv)) @ Matrix.Diagonal(Vector((s, s, s, 1.0))) @ Matrix(R.tolist()).to_4x4()
    return p - piv, M


# ---------------------------------------------------------------- surface classes from the picture

def picture(name):
    img = bpy.data.images.load(os.path.join(INPUTS, name + ".png"))
    img.colorspace_settings.name = "sRGB"
    w, h = img.size
    px = np.array(img.pixels[:], np.float32).reshape(h, w, 4)
    bpy.data.images.remove(img)
    fg = px[..., 3] > 0.5
    ys, xs = np.nonzero(fg)
    return px, (xs.min(), xs.max(), ys.min(), ys.max())


def classify(key, spec, ob, M, raw_co):
    """Vertex attribute 'mask' (point colour): 1 cloth or sleeve, 0 bone or skin."""
    px, (x0, x1, y0, y1) = picture(spec["picture"])
    h, w = px.shape[:2]
    V = verts_of(ob)
    Minv = np.array(M.inverted())
    raw = V @ Minv[:3, :3].T + Minv[:3, 3]
    # Image axes: camera at -Y sees +X to the right; camera at +X sees +Y to the right.
    ua, va = (0, 2) if spec["cam"] == "-y" else (1, 2)
    u = (raw[:, ua] - raw_co[:, ua].min()) / np.ptp(raw_co[:, ua])
    v = (raw[:, va] - raw_co[:, va].min()) / np.ptp(raw_co[:, va])
    ix = np.clip(np.round(x0 + u * (x1 - x0)).astype(int), 0, w - 1)
    iy = np.clip(np.round(y0 + v * (y1 - y0)).astype(int), 0, h - 1)  # pixels are stored bottom-up
    rgb = px[iy, ix, :3]
    a = px[iy, ix, 3]
    mx, mn = rgb.max(1), rgb.min(1)
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    if spec["classes"] == "cloth":
        cloth = ((sat < 0.26) & (mx > 0.1) & (mx < 0.55)).astype(np.float64)
    else:
        cloth = ((mx < 0.36) & (raw[:, 1] < -0.02)).astype(np.float64)
    cloth[a < 0.5] = np.nan

    # Vertices facing the camera keep their pixel (the picture shows the front-most surface,
    # and what lies behind it is hidden in the game too); the rest copy the nearest of them.
    cam_dir = np.array([0.0, -1.0, 0.0]) if spec["cam"] == "-y" else np.array([1.0, 0.0, 0.0])
    d = Vector((np.array(M.to_3x3()) @ cam_dir)).normalized()
    nrm = np.empty(len(V) * 3, np.float32)
    ob.data.vertices.foreach_get("normal", nrm)
    nrm = nrm.reshape(-1, 3)
    seen = np.zeros(len(V), bool)
    facing = (nrm @ np.array(d) > -0.05) & ~np.isnan(cloth)
    t = time.time()
    seen[facing] = True
    kd = KDTree(int(seen.sum()))
    idx = np.nonzero(seen)[0]
    for n_, k in enumerate(idx):
        kd.insert(V[k], int(n_))
    kd.balance()
    out = cloth.copy()
    for k in np.nonzero(~seen)[0]:
        _, j, _ = kd.find(V[k])
        out[k] = cloth[idx[j]]
    log(f"classes: {seen.mean() * 100:.0f} % facing the camera, {np.nanmean(out) * 100:.0f} % {spec['classes']} "
        f"({time.time() - t:.0f}s)")
    # Blur over the surface.
    F = np.empty(len(ob.data.loops), np.int32)
    ob.data.loops.foreach_get("vertex_index", F)
    E = edges_of(F.reshape(-1, 3))
    m = np.nan_to_num(out)
    i, j = E[:, 0], E[:, 1]
    deg = np.bincount(i, minlength=len(V)) + np.bincount(j, minlength=len(V))
    for _ in range(10):
        m = 0.5 * m + 0.5 * (np.bincount(i, m[j], len(V)) + np.bincount(j, m[i], len(V))) / np.maximum(deg, 1)
    attr = ob.data.color_attributes.new("mask", "FLOAT_COLOR", "POINT")
    col = np.zeros((len(V), 4), np.float32)
    col[:, :3] = m[:, None]
    col[:, 3] = 1
    attr.data.foreach_set("color", col.ravel())


# ---------------------------------------------------------------- source material (baked)

def scan(name, kind):
    os.makedirs(SCANS, exist_ok=True)
    path = os.path.join(SCANS, f"{name}_{kind}_1k.jpg")
    if not os.path.exists(path):
        req = urllib.request.Request(SCAN_URL.format(name, kind), headers={"User-Agent": "Mozilla/5.0"})
        with urllib.request.urlopen(req, timeout=60) as r, open(path, "wb") as f:
            f.write(r.read())
    return path


class Nodes:
    def __init__(self, mat):
        mat.use_nodes = True
        self.nt = mat.node_tree
        self.nt.nodes.clear()
        tc = self.new("ShaderNodeTexCoord")
        self.obj = tc.outputs["Object"]

    def new(self, kind, **props):
        node = self.nt.nodes.new(kind)
        for k, v in props.items():
            setattr(node, k, v)
        return node

    def feed(self, sock, v):
        if isinstance(v, bpy.types.NodeSocket):
            self.nt.links.new(v, sock)
        else:
            sock.default_value = v

    def noise(self, scale, detail=4.0, rough=0.55, vec=None, dims="3D"):
        n = self.new("ShaderNodeTexNoise", noise_dimensions=dims)
        self.feed(n.inputs["Vector"], vec if vec is not None else self.obj)
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        return n.outputs["Fac"]

    def ramp(self, fac, a, b, lo=0.0, hi=1.0):
        """Map range: fac lo..hi -> a..b (clamped)."""
        m = self.new("ShaderNodeMapRange", clamp=True)
        self.feed(m.inputs["Value"], fac)
        m.inputs["From Min"].default_value = lo
        m.inputs["From Max"].default_value = hi
        m.inputs["To Min"].default_value = a
        m.inputs["To Max"].default_value = b
        return m.outputs["Result"]

    def math(self, op, a, b=0.0):
        m = self.new("ShaderNodeMath", operation=op, use_clamp=False)
        self.feed(m.inputs[0], a)
        self.feed(m.inputs[1], b)
        return m.outputs[0]

    def mix(self, fac, a, b, blend="MIX"):
        m = self.new("ShaderNodeMix", data_type="RGBA", blend_type=blend)
        self.feed(m.inputs[0], fac)
        self.feed(m.inputs[6], a)
        self.feed(m.inputs[7], b)
        return m.outputs[2]

    def mixf(self, fac, a, b):
        m = self.new("ShaderNodeMix", data_type="FLOAT")
        self.feed(m.inputs[0], fac)
        self.feed(m.inputs[2], a)
        self.feed(m.inputs[3], b)
        return m.outputs[0]

    def image(self, path, scale, data=False):
        n = self.new("ShaderNodeTexImage", projection="BOX", projection_blend=0.35)
        n.image = bpy.data.images.load(path, check_existing=True)
        if data:
            n.image.colorspace_settings.name = "Non-Color"
        mp = self.new("ShaderNodeMapping")
        self.feed(mp.inputs["Vector"], self.obj)
        mp.inputs["Scale"].default_value = (scale, scale, scale)
        self.feed(n.inputs["Vector"], mp.outputs["Vector"])
        return n.outputs["Color"]

    def luma(self, col):
        n = self.new("ShaderNodeRGBToBW")
        self.feed(n.inputs["Color"], col)
        return n.outputs["Val"]


def source_material(key):
    """Procedural surface on the dense mesh. Returns the material and the sockets to bake."""
    mat = bpy.data.materials.new("source_" + key)
    N = Nodes(mat)
    obj = N.obj
    sep = N.new("ShaderNodeSeparateXYZ")
    N.feed(sep.inputs["Vector"], obj)
    height = sep.outputs["Z"]

    # Cavities: local ambient occlusion and concavity of the dense mesh.
    ao = N.new("ShaderNodeAmbientOcclusion", samples=16, only_local=True)
    ao.inputs["Distance"].default_value = 0.03 if key != "hand" else 0.012
    geo = N.new("ShaderNodeNewGeometry")
    cav = N.ramp(geo.outputs["Pointiness"], 1.0, 0.0, 0.43, 0.5)
    crev = N.math("MAXIMUM", N.ramp(ao.outputs["AO"], 1.0, 0.0, 0.35, 0.95), N.math("MULTIPLY", cav, 0.7))
    mud = N.mix(1.0, N.image(scan("brown_mud_03", "diff"), 3.0), lin(120, 100, 80), "MULTIPLY")
    mask_attr = N.new("ShaderNodeAttribute", attribute_name="mask", attribute_type="GEOMETRY")
    mask = N.ramp(mask_attr.outputs["Fac"], 0.0, 1.0, 0.35, 0.65) if key != "skeleton" else 0.0

    if key == "hand":
        # The sleeve by place along the arm (elbow at the origin, fingers toward -Y, 0.55 m),
        # not by the picture mask: that mask, blurred over the voxel surface, left patches of
        # wool all over the hand. The cuff ends at 39 % of the arm, as in the picture, with a
        # frayed edge from noise. (Claude, package X.)
        cuff = N.math("ADD", sep.outputs["Y"], N.math("MULTIPLY", N.math("SUBTRACT", N.noise(55.0, 3.0), 0.5), 0.05))
        mask = N.ramp(cuff, 0.0, 1.0, -0.222, -0.206)
        # Pale grey skin: faint blotches, dirt in the creases and at the fingertips.
        blot = N.noise(18.0, 4.0, 0.6)
        skin = N.mix(N.ramp(blot, 0.0, 1.0, 0.35, 0.7), lin(170, 160, 152), lin(150, 140, 136))
        pores = N.noise(140.0, 2.0, 0.5)
        skin = N.mix(N.ramp(pores, 0.0, 0.12, 0.4, 0.7), skin, lin(120, 108, 100))
        grime = N.math("MULTIPLY", crev, N.ramp(N.noise(9.0, 3.0), 0.55, 1.0, 0.3, 0.7))
        skin = N.mix(N.math("MULTIPLY", grime, 0.85), skin, N.mix(1.0, mud, lin(150, 140, 130), "MULTIPLY"))
        skin_rough = N.ramp(crev, 0.55, 0.8)
        # Ragged dark wool: the hessian weave, almost black, a little brown, lighter fuzz.
        weave = N.image(scan("hessian_230", "diff"), 9.0)
        wool = N.mix(1.0, weave, lin(78, 70, 62), "MULTIPLY")
        wool = N.mix(N.ramp(N.noise(7.0, 4.0), 0.0, 0.6, 0.45, 0.75), wool, lin(28, 24, 21))
        wool = N.mix(N.math("MULTIPLY", crev, 0.6), wool, lin(14, 12, 10))
        color = N.mix(mask, skin, wool)
        rough = N.mixf(mask, skin_rough, 0.95)
        bump_h = N.math("ADD", N.math("MULTIPLY", N.luma(weave), mask),
                        N.math("MULTIPLY", pores, N.math("SUBTRACT", 1.0, mask)))
        bump_strength = 0.25
    else:
        # Old bone: yellow-brown mottling, darker stains, pores, dirt in the recesses and
        # where it lay on the ground.
        mott = N.noise(9.0, 5.0, 0.6)
        bone = N.mix(N.ramp(mott, 0.0, 1.0, 0.3, 0.7), lin(200, 180, 140), lin(140, 112, 74))
        fine = N.noise(70.0, 3.0, 0.5)
        bone = N.mix(N.ramp(fine, 0.0, 0.25, 0.45, 0.75), bone, lin(118, 94, 62))
        stain_n = N.noise(2.6, 3.0, 0.5)
        stains = N.ramp(stain_n, 0.0, 0.45, 0.63, 0.76)
        bone = N.mix(stains, bone, lin(92, 70, 46))
        ground = N.ramp(height, 1.0, 0.0, 0.0, 0.05)
        dirt = N.math("MAXIMUM", crev, N.math("MULTIPLY", ground, 0.8))
        dirt = N.math("MULTIPLY", dirt, N.ramp(N.noise(6.0, 3.0), 0.6, 1.0, 0.3, 0.7))
        bone = N.mix(N.math("MULTIPLY", dirt, 0.9), bone, N.mix(1.0, mud, lin(120, 105, 90), "MULTIPLY"))
        bone_rough = N.ramp(dirt, 0.72, 0.92)
        # Rotten rags: hessian, dark grey-brown, blotches of rot, darker in the folds.
        weave = N.image(scan("hessian_230", "diff"), 4.0)
        rag = N.mix(1.0, weave, lin(110, 102, 92), "MULTIPLY")
        rot = N.ramp(N.noise(5.0, 4.0, 0.6), 0.0, 0.75, 0.5, 0.72)
        rag = N.mix(rot, rag, lin(34, 32, 24))
        rag = N.mix(N.math("MULTIPLY", crev, 0.7), rag, lin(20, 17, 14))
        color = N.mix(mask, bone, rag)
        rough = N.mixf(mask, bone_rough, 0.96)
        bump_h = N.math("ADD", N.math("MULTIPLY", N.luma(weave), mask),
                        N.math("MULTIPLY", fine, N.math("SUBTRACT", 1.0, mask)))
        bump_strength = 0.3
    bump = N.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = bump_strength
    bump.inputs["Distance"].default_value = 0.002
    N.feed(bump.inputs["Height"], bump_h)
    bsdf = N.new("ShaderNodeBsdfPrincipled")
    N.feed(bsdf.inputs["Base Color"], color)
    N.feed(bsdf.inputs["Roughness"], rough)
    N.feed(bsdf.inputs["Normal"], bump.outputs["Normal"])
    out = N.new("ShaderNodeOutputMaterial")
    emit = N.new("ShaderNodeEmission")
    return mat, N, dict(bsdf=bsdf, out=out, emit=emit, color=color, rough=rough, ao=ao.outputs["AO"])


# ---------------------------------------------------------------- game meshes

def uv_overlap(uv, res=TEX):
    """Share of covered texel centres that lie in more than one UV triangle."""
    count = np.zeros((res, res), np.int16)
    px = uv * res - 0.5
    for t in px:
        lo = np.floor(t.min(0)).astype(int)
        hi = np.ceil(t.max(0)).astype(int)
        xs, ys = np.meshgrid(np.arange(max(lo[0], 0), min(hi[0], res - 1) + 1),
                             np.arange(max(lo[1], 0), min(hi[1], res - 1) + 1))
        if xs.size == 0:
            continue
        a, b, c = t
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-12:
            continue
        w1 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / den
        w2 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / den
        inside = (w1 >= 0) & (w2 >= 0) & (w1 + w2 <= 1)
        count[ys[inside], xs[inside]] += 1
    return float((count > 1).sum() / max((count > 0).sum(), 1))


def folded_faces(uv):
    """Sweep triangle bounds, then test all six separating axes. Touching edges are fine."""
    t = uv.astype(np.float64)
    lo, hi = t.min(1), t.max(1)
    order = np.argsort(lo[:, 0])
    x = lo[order, 0]
    pairs = []
    for pos, i in enumerate(order):
        j = order[pos + 1:np.searchsorted(x, hi[i, 0])]
        j = j[(lo[j, 1] < hi[i, 1]) & (hi[j, 1] > lo[i, 1])]
        pairs.extend((i, k) for k in j)
    if not pairs:
        return []
    i, j = np.asarray(pairs).T
    edges = np.roll(t, 1, axis=1) - t
    axes = np.concatenate((edges[i], edges[j]), axis=1)[:, :, ::-1] * [1, -1]
    a = t[i] @ axes.transpose(0, 2, 1)
    b = t[j] @ axes.transpose(0, 2, 1)
    hit = (np.minimum(a.max(1), b.max(1)) - np.maximum(a.min(1), b.min(1)) > 1e-16).all(1)
    return np.unique(np.concatenate((i[hit], j[hit])))


def body_lods(high, spec):
    """Unwrap each level independently. A collapsed seam can fold across another island."""
    levels = []
    for level, scale in enumerate((1.0, 0.30, 0.08)):
        ob = high.copy() if level == 0 else levels[0].copy()
        ob.data = ob.data.copy()
        bpy.context.scene.collection.objects.link(ob)
        ob.name = ob.data.name = spec["name"] + "_LOD" + str(level)
        for attr in list(ob.data.color_attributes):
            ob.data.color_attributes.remove(attr)
        select_only(ob)
        if level == 2:
            # Close small tunnels before collapse to avoid the topology floor of the ribs.
            # Expand thin sheets by four millimetres so that feet and fingers survive.
            expand = ob.modifiers.new("Far thickness", "DISPLACE")
            expand.strength = 0.004
            expand.mid_level = 0.0
            bpy.ops.object.modifier_apply(modifier=expand.name)
            mod = ob.modifiers.new("Far silhouette", "REMESH")
            mod.mode = "VOXEL"
            mod.voxel_size = 0.010
            bpy.ops.object.modifier_apply(modifier=mod.name)
            remove_far_fragments(ob)
        decimate_to(ob, spec["lod0"] * 0.995 * scale)
        ob.data.shade_smooth()
        log(ob.name, triangles(ob))
        levels.append(ob)

    # Pack one atlas for the three levels, favouring the near model.
    for ob, density in zip(levels, (1.0, 0.42, 0.23)):
        select_only(ob)
        bpy.context.scene.tool_settings.use_uv_select_sync = True
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(56), island_margin=0.0001)
        bpy.ops.object.mode_set(mode="OBJECT")
        # Give folded triangles their own islands before the final pack.
        layer = ob.data.uv_layers.active.data
        uv = np.array([v.uv[:] for v in layer], dtype=np.float32).reshape(-1, 3, 2)
        bad = folded_faces(uv)
        log("Separate UV faces", len(bad))
        for n, i in enumerate(bad):
            uv[i] += (2 + n % 32, 2 + n // 32)
        area = sum(p.area for p in ob.data.polygons)
        a, b = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
        uv_area = np.abs(a[:, 0]*b[:, 1] - a[:, 1]*b[:, 0]).sum() * 0.5
        uv *= density * math.sqrt(area / uv_area)
        layer.foreach_set("uv", uv.ravel())
    select_only(levels)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, shape_method="CONVEX", margin_method="ADD", margin=0.0012)
    bpy.ops.object.mode_set(mode="OBJECT")
    packed = np.concatenate([np.array([v.uv[:] for v in ob.data.uv_layers.active.data]) for ob in levels])
    assert not len(folded_faces(packed.reshape(-1, 3, 2))), "Overlapping body UVs"
    return levels


def remove_far_fragments(ob):
    # The coarse voxel pass can leave isolated chips. Keep the connected silhouette.
    import bmesh
    faces = np.array([p.vertices[:] for p in ob.data.polygons])
    labels = components(len(ob.data.vertices), edges_of(faces))
    largest = np.bincount(labels).argmax()
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    loose = [v for v in bm.verts if labels[v.index] != largest]
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    log("Far mesh after cleanup", triangles(ob))


def body_maps(key, spec, high, levels, out_dir):
    # Join copies for one bake, leaving the exported meshes separate.
    copies = []
    for ob in levels:
        twin = ob.copy()
        twin.data = ob.data.copy()
        bpy.context.scene.collection.objects.link(twin)
        copies.append(twin)
    select_only(copies)
    bpy.ops.object.join()
    target = copies[0]
    textures(key, spec, high, target, out_dir)
    bpy.data.objects.remove(target)


def lods(high, spec):
    if spec["folder"] == "remains":
        return body_lods(high, spec)
    name = spec["name"]
    lod0 = high.copy()
    lod0.data = high.data.copy()
    bpy.context.scene.collection.objects.link(lod0)
    for a in [a.name for a in lod0.data.color_attributes]:
        lod0.data.color_attributes.remove(lod0.data.color_attributes[a])
    decimate_to(lod0, spec["lod0"] * 0.995)
    lod0.name = lod0.data.name = name + "_LOD0"
    lod0.data.shade_smooth()
    # UV islands come from a smoothed twin of LOD0 (same triangles): the faceted bones would
    # break into thousands of tiny islands, the smooth twin gives fewer, larger ones. The
    # skeleton still has about two thousand (small bones), so the gutter is kept narrow.
    T = np.empty(len(lod0.data.loops), np.int32)
    lod0.data.loops.foreach_get("vertex_index", T)
    twin = mesh_from("uv_twin", taubin(verts_of(lod0), edges_of(T.reshape(-1, 3)), 30), T.reshape(-1, 3))
    select_only(twin)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.0, area_weight=0.0,
                             correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, shape_method="CONCAVE", margin_method="FRACTION", margin=0.0015)
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = np.empty(len(T) * 2, np.float32)
    twin.data.uv_layers.active.data.foreach_get("uv", uv)
    bpy.data.objects.remove(twin)
    layer = lod0.data.uv_layers.new(name="UVMap")
    layer.data.foreach_set("uv", uv)
    select_only(lod0)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.context.scene.tool_settings.use_uv_select_sync = True
    bpy.ops.mesh.select_all(action="DESELECT")
    bpy.ops.uv.select_overlap()
    bpy.ops.object.mode_set(mode="OBJECT")
    overlap = sum(p.select for p in lod0.data.polygons)
    uv = np.empty(len(lod0.data.loops) * 2, np.float32)
    lod0.data.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 3, 2)
    d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    log(f"UV texels covered twice (1K raster): {uv_overlap(uv) * 100:.2f} % of the covered ones")
    log(f"UV area used {np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]).sum() / 2 * 100:.0f} %, "
        f"bounds {uv.reshape(-1, 2).min(0).round(3)}..{uv.reshape(-1, 2).max(0).round(3)}")
    log(f"{lod0.name}: {triangles(lod0)} tris, UV faces overlapping: {overlap}")
    out = [lod0]
    for k, ratio in ((1, 0.30), (2, 0.08)):
        lo = lod0.copy()
        lo.data = lod0.data.copy()
        bpy.context.scene.collection.objects.link(lo)
        decimate_to(lo, triangles(lod0) * ratio)
        lo.name = lo.data.name = f"{name}_LOD{k}"
        lo.data.shade_smooth()
        out.append(lo)
    return out


# ---------------------------------------------------------------- textures

def new_image(name, data):
    img = bpy.data.images.new(name, TEX, TEX, alpha=False, is_data=data)
    img.colorspace_settings.name = "Non-Color" if data else "sRGB"
    return img


def bake(high, lod0, kind, image, samples, spec, margin=8):
    mat = lod0.data.materials[0]
    node = mat.node_tree.nodes.get("bake_target")
    node.image = image
    mat.node_tree.nodes.active = node
    bpy.context.scene.cycles.samples = samples
    select_only([lod0, high])
    t = time.time()
    bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=spec["cage"],
                        max_ray_distance=spec["ray"], margin=margin, margin_type="EXTEND", use_clear=True,
                        normal_space="TANGENT")
    log(f"bake {kind} in {time.time() - t:.0f}s")
    return np.array(image.pixels[:], np.float32).reshape(TEX, TEX, 4)


def dilate(px, cover, steps=64):
    """Grow the baked islands over the empty texels (keeps mipmaps and the average clean)."""
    px = px.copy()
    filled = cover.copy()
    for _ in range(steps):
        if filled.all():
            break
        acc = np.zeros_like(px)
        cnt = np.zeros(filled.shape, np.float32)
        for sh in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            acc += np.roll(px * filled[..., None], sh, (0, 1))
            cnt += np.roll(filled, sh, (0, 1))
        new = ~filled & (cnt > 0)
        px[new] = acc[new] / cnt[new][:, None]
        filled |= new
    px[~filled] = px[cover].mean(0)
    return px


def textures(key, spec, high, lod0, out_dir):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.use_denoising = False
    world = bpy.data.worlds.new("bake_world")
    sc.world = world
    world.light_settings.distance = 0.12 if key != "hand" else 0.05

    mat, N, o = source_material(key)
    high.data.materials.clear()
    high.data.materials.append(mat)
    high.data.shade_smooth()
    target = bpy.data.materials.new(spec["name"])
    target.use_nodes = True
    tn = target.node_tree.nodes.new("ShaderNodeTexImage")
    tn.name = "bake_target"
    lod0.data.materials.clear()
    lod0.data.materials.append(target)
    nt = N.nt

    def show(sock):
        for lk in list(o["out"].inputs["Surface"].links):
            nt.links.remove(lk)
        if sock is None:
            nt.links.new(o["bsdf"].outputs[0], o["out"].inputs["Surface"])
        else:
            nt.links.new(sock, o["emit"].inputs["Color"])
            nt.links.new(o["emit"].outputs[0], o["out"].inputs["Surface"])

    show(None)
    nor = bake(high, lod0, "NORMAL", new_image("nor", True), 4, spec)
    show(o["color"])
    diff = bake(high, lod0, "EMIT", new_image("diff", False), 8, spec)
    show(o["rough"])
    rough = bake(high, lod0, "EMIT", new_image("rough", True), 4, spec)
    if key == "hand":
        # The hand's game mesh lies within millimetres of the dense one, and the AO bake took it
        # for an occluder: half the skin came out black in sharp patches. The source's own AO
        # node sees the dense mesh only (only_local). (Claude, package X.)
        show(o["ao"])
        ao = bake(high, lod0, "EMIT", new_image("ao", True), 48, spec)
    else:
        # Only the dense surface should occlude itself, never the overlapping LODs.
        show(o["ao"])
        ao = bake(high, lod0, "EMIT", new_image("ao", True), 4, spec)
    one = N.new("ShaderNodeValue")
    one.outputs[0].default_value = 1.0
    show(one.outputs[0])
    cover = bake(high, lod0, "EMIT", new_image("cover", True), 1, spec, margin=0)[..., 0] > 0.5
    log(f"UV coverage {cover.mean() * 100:.0f} %")
    nor, diff, rough, ao = (dilate(x, cover) for x in (nor, diff, rough, ao))

    tex = os.path.join(out_dir, "textures")
    os.makedirs(tex, exist_ok=True)

    def save(kind, px, data):
        img = new_image(kind, data)
        img.pixels.foreach_set(px.astype(np.float32).ravel())
        img.filepath_raw = os.path.join(tex, f"{spec['name']}_{kind}_1k.png")
        img.file_format = "PNG"
        img.save()
        return img.filepath_raw

    a = np.clip(ao[..., 0] * 0.85 + 0.15, 0, 1)
    arm = np.stack([a, rough[..., 0], np.zeros_like(a), np.ones_like(a)], -1)
    paths = [save("diff", diff, False), save("nor_gl", nor, True), save("arm", arm, True)]
    srgb = diff[..., :3]
    linear = np.where(srgb <= 0.04045, srgb / 12.92, ((srgb + 0.055) / 1.055) ** 2.4)
    lum = (linear @ np.array([0.2126, 0.7152, 0.0722]))[cover]
    log(f"albedo linear luminance mean {lum.mean():.3f} (p5 {np.percentile(lum, 5):.3f}, p95 {np.percentile(lum, 95):.3f}), "
        f"roughness {rough[..., 0].mean():.2f}, AO mean {a.mean():.2f}")
    return paths


def game_material(spec, objs, out_dir):
    mat = bpy.data.materials.get(spec["name"])
    nt = mat.node_tree
    nt.nodes.clear()
    tex = os.path.join(out_dir, "textures")

    def img(kind, data):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(os.path.join(tex, f"{spec['name']}_{kind}_1k.png"), check_existing=False)
        if data:
            n.image.colorspace_settings.name = "Non-Color"
        return n
    d, a, nm = img("diff", False), img("arm", True), img("nor_gl", True)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    out = nt.nodes.new("ShaderNodeOutputMaterial")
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
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
    for ob in objs:
        ob.data.materials.clear()
        ob.data.materials.append(mat)


def export(spec, objs, out_dir):
    path = os.path.join(out_dir, spec["name"] + ".fbx")
    select_only(objs)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", use_mesh_modifiers=True, use_tspace=False,
                             use_triangles=True, path_mode="STRIP", add_leaf_bones=False, bake_anim=False)
    for ob in objs:
        co = verts_of(ob)
        log(f"EXPORT {ob.name}: {triangles(ob)} tris, x {co[:, 0].min():.3f}..{co[:, 0].max():.3f}, "
            f"y {co[:, 1].min():.3f}..{co[:, 1].max():.3f}, z {co[:, 2].min():.3f}..{co[:, 2].max():.3f}")
    log("EXPORT", path)


# ---------------------------------------------------------------- control render

def control_render(spec, lod0):
    """960x540: left the view of a standing player about 3 m away, right a close look."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 40
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 480, 540
    sc.view_settings.view_transform = "AgX"
    world = bpy.data.worlds.new("overcast")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.45, 0.5, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    sc.world = world
    for ob in sc.objects:
        ob.hide_render = ob is not lod0
    ground = bpy.data.meshes.new("ground")
    ground.from_pydata([(-20, -20, 0), (20, -20, 0), (20, 20, 0), (-20, 20, 0)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("ground", ground)
    sc.collection.objects.link(g)
    gm = bpy.data.materials.new("ground")
    gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = lin(62, 60, 56)
    gm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
    ground.materials.append(gm)
    if spec["view"] == "seated":
        wall = bpy.data.meshes.new("wall")
        wall.from_pydata([(-3, 0.002, 0), (3, 0.002, 0), (3, 0.002, 3), (-3, 0.002, 3)], [], [(0, 1, 2, 3)])
        w = bpy.data.objects.new("wall", wall)
        sc.collection.objects.link(w)
        wall.materials.append(gm)
    if spec["view"] == "hand":
        lod0.location = (0, 0, 1.1)
    sun = bpy.data.lights.new("sun", "SUN")
    sun.energy = 3.0
    sun.angle = math.radians(4)
    s = bpy.data.objects.new("sun", sun)
    sc.collection.objects.link(s)
    s.rotation_euler = (math.radians(40), 0, math.radians(-35))
    cam_d = bpy.data.cameras.new("cam")
    cam = bpy.data.objects.new("cam", cam_d)
    sc.collection.objects.link(cam)
    sc.camera = cam
    co = verts_of(lod0) + np.array(lod0.location)
    c = Vector(((co.min(0) + co.max(0)) / 2).tolist())
    if spec["view"] == "lying":
        views = [(Vector((1.2, -2.7, 1.65)), c, 32), (Vector((0.6, -0.9, 0.75)), c + Vector((0, -0.45, 0)), 40)]
    elif spec["view"] == "seated":
        views = [(Vector((0.8, -2.9, 1.65)), c, 32), (Vector((0.45, -1.1, 0.75)), c + Vector((0, 0, 0.1)), 40)]
    else:
        views = [(Vector((0.5, -1.1, 1.65)), c, 40), (Vector((0.35, -0.5, 1.35)), c + Vector((0, -0.12, 0)), 45)]
    panels = []
    for k, (pos, look, lens) in enumerate(views):
        cam.location = Vector((c.x + pos.x, c.y + pos.y, pos.z))
        cam_d.lens = lens
        cam.rotation_euler = (look - cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(SCRATCH, f"_{spec['name']}_{k}.png")
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(sc.render.filepath, check_existing=False)
        panels.append(np.array(im.pixels[:], np.float32).reshape(540, 480, 4))
        bpy.data.images.remove(im)
    both = np.concatenate(panels, axis=1)
    img = bpy.data.images.new("control", 960, 540, alpha=False)
    img.pixels.foreach_set(both.ravel())
    img.filepath_raw = os.path.join(SCRATCH, f"{spec['name']}_control.png")
    img.file_format = "PNG"
    img.save()
    log("RENDER", img.filepath_raw)


# ---------------------------------------------------------------- build

def build(key, render=True):
    spec = SPECS[key]
    t0 = time.time()
    co, F = load_raw(spec["ply"])
    log(f"{key}: raw {len(co)} vertices, {len(F)} triangles")
    co, F = keep_islands(co, F)
    before = step_measure(co, F)
    raw_co = co.copy()
    p, M = place(key, co)
    # The raw surface is not manifold (edges with one, three or four faces, many thin parts
    # are open sheets), which stops the decimator and confuses the UV unwrap. Give the sheets
    # a thickness, rebuild everything as one closed surface from a fine voxel grid, drop what
    # the grid left loose, then smooth the steps away.
    high = mesh_from(spec["name"] + "_high", p, F)
    sd = high.modifiers.new("shell", "SOLIDIFY")
    sd.thickness = spec["shell"]
    sd.offset = 0.0
    sd.use_rim = True
    select_only(high)
    bpy.ops.object.modifier_apply(modifier=sd.name)
    md = high.modifiers.new("rm", "REMESH")
    md.mode = "VOXEL"
    md.voxel_size = spec["voxel"]
    md.adaptivity = 0.0
    select_only(high)
    bpy.ops.object.modifier_apply(modifier=md.name)
    V = verts_of(high)
    F2 = np.empty(len(high.data.polygons) * 4, np.int32)
    high.data.polygons.foreach_get("vertices", F2)
    F2 = F2.reshape(-1, 4)
    F2 = np.concatenate([F2[:, [0, 1, 2]], F2[:, [0, 2, 3]]])
    bpy.data.objects.remove(high)
    V, F2 = keep_islands(V, F2, spec["speck"])
    V = taubin(V, edges_of(F2), spec["smooth"])
    log(f"axis-aligned face area {before * 100:.1f} % raw -> {step_measure(V, F2) * 100:.1f} % after voxel "
        f"{spec['voxel'] * 1000:.1f} mm and {spec['smooth']} passes; size {np.round(np.ptp(V, 0), 3)} m")
    high = mesh_from(spec["name"] + "_high", V, F2)
    decimate_to(high, spec["high"])
    log(f"bake source {triangles(high)} tris")
    if spec["classes"]:
        classify(key, spec, high, M, raw_co)
    objs = lods(high, spec)
    out_dir = os.path.join(GENERATED, spec["folder"])
    os.makedirs(out_dir, exist_ok=True)
    if key == "hand":
        textures(key, spec, high, objs[0], out_dir)
    else:
        body_maps(key, spec, high, objs, out_dir)
    game_material(spec, objs, out_dir)
    export(spec, objs, out_dir)
    if render:
        control_render(spec, objs[0])
    log(f"{key} done in {time.time() - t0:.0f}s")


if __name__ == "__main__":
    a = args()
    keys = [k for k in SPECS if k in a] or list(SPECS)
    for k in keys:
        build(k, render="norender" not in a)
