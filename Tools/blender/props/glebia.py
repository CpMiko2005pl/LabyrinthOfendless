"""Glebia (the Deep, from 6 km): black stone with glowing veins.

Blender 5.1 -b -t 4 -P Tools/blender/props/glebia.py -- [preview|Name ...]

Builds, in Assets/_Project/Models/Props/Glebia/ (each with LOD0/LOD1/LOD2,
pivot on the ground, Y-up in Unity after FBX axis bake):
  ShardSmall, Shard, SpikeCluster  - obsidian shards/spikes, three sizes
  Monolith                        - a veined slab
  FloatingCluster                 - stone fragments hanging in the air (pivot = centre)
  CrackedArch                     - a cracked arch that leads nowhere
  BlackPool                       - shallow disc for the black still water material

Textures are made once from the CC0 ambientCG Rock064 scan already in the
repo (Assets/_Project/Textures/Stone/Rock064): a near-black wet grade for
the diffuse, AO/roughness/metal repacked, the scan normal kept, and a vein
mask + emissive map whose thin branching veins sit in the scan's cracks.
The same set is copied to Assets/_Project/Textures/Stone/glebia_black/ for
the wall/ground shader proposal (docs/krainy/glebia.md, point a).
The alien sky (wrong stars, a second dim large moon) is painted once into
Assets/_Project/Textures/World/T_GlebiaSky_2k.png (equirect 2048x1024).
"""
import math
import os
import random
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import proplib as p

FOLDER = "Glebia"
TEXDIR = os.path.join(p.PROPS, FOLDER, "textures")
WALLTEX = os.path.join(p.ROOT, "Assets", "_Project", "Textures", "Stone", "glebia_black")
SKYPATH = os.path.join(p.ROOT, "Assets", "_Project", "Textures", "World", "T_GlebiaSky_2k.png")
SCAN = os.path.join(p.ROOT, "Assets", "_Project", "Textures", "Stone", "Rock064")

p.SETS["black_stone"] = FOLDER

# ---------------------------------------------------------------- textures

def load_scan(name, size=1024):
    img = bpy.data.images.load(os.path.join(SCAN, name), check_existing=True)
    img.scale(size, size)
    arr = np.array(img.pixels[:], dtype=np.float32).reshape(size, size, 4)
    bpy.data.images.remove(img)
    return arr


def save_img(arr, path):
    if arr.ndim == 2:
        arr = arr[:, :, None]
    if arr.shape[2] == 1:
        arr = np.repeat(arr, 3, axis=2)
    h, w = arr.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=arr.shape[2] == 4)
    flat = np.clip(arr, 0.0, 1.0).astype(np.float32)
    if flat.shape[2] == 3:
        flat = np.dstack([flat, np.ones((h, w, 1), np.float32)])
    img.pixels[:] = flat.ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    print("TEXTURE", path)


def blur(a, passes=2):
    for _ in range(passes):
        a = (a + np.roll(a, 1, 0) + np.roll(a, -1, 0) + np.roll(a, 1, 1) + np.roll(a, -1, 1)) * 0.2
    return a


def vein_mask(crack, seed=614):
    """Thin branching veins, tileable (drawn with wrap copies), kept in cracks."""
    s = 1024
    mask = np.zeros((s, s), np.float32)
    rnd = random.Random(seed)

    def splat(x, y, r, v):
        for ox in (-s, 0, s):
            for oy in (-s, 0, s):
                xi, yi = int(x) + ox, int(y) + oy
                for dx in range(-r, r + 1):
                    for dy in range(-r, r + 1):
                        xx, yy = xi + dx, yi + dy
                        if 0 <= xx < s and 0 <= yy < s and dx * dx + dy * dy <= r * r:
                            mask[yy, xx] = max(mask[yy, xx], v)

    def walk(x, y, ang, steps, width, v):
        for i in range(steps):
            ang += rnd.uniform(-0.38, 0.38)
            step = rnd.uniform(4.0, 8.0)
            nx, ny = x + math.cos(ang) * step, y + math.sin(ang) * step
            w = max(1, int(width * (1.0 - i / max(1, steps)) + 0.5))
            sub = max(2, int(step / 1.4))
            for k in range(sub + 1):  # substeps keep the vein a line, not dots
                splat((x + (nx - x) * k / sub) % s, (y + (ny - y) * k / sub) % s,
                      w, v * (1.0 - 0.5 * i / max(1, steps)))
            x, y = nx % s, ny % s
            if rnd.random() < 0.055 and width > 1:
                walk(x, y, ang + rnd.choice([-1, 1]) * rnd.uniform(0.5, 1.1),
                     steps // 2, width - 1, v * 0.8)

    for _ in range(26):
        walk(rnd.uniform(0, s), rnd.uniform(0, s), rnd.uniform(0, 6.283),
             rnd.randint(40, 110), rnd.choice([2, 2, 3]), rnd.uniform(0.75, 1.0))
    mask = blur(mask, 2)
    # Veins live in the stone's cracks and joints, not across flat faces.
    mask *= 0.30 + 0.70 * np.clip(crack * 1.6, 0.0, 1.0)
    return np.clip(mask, 0.0, 1.0)


def make_textures():
    os.makedirs(TEXDIR, exist_ok=True)
    os.makedirs(WALLTEX, exist_ok=True)
    color = load_scan("Rock064_2K-JPG_Color.jpg")
    ao = load_scan("Rock064_2K-JPG_AmbientOcclusion.jpg")[:, :, 0]
    rough = load_scan("Rock064_2K-JPG_Roughness.jpg")[:, :, 0]
    disp = load_scan("Rock064_2K-JPG_Displacement.jpg")[:, :, 0]
    normal = load_scan("Rock064_2K-JPG_NormalGL.jpg")

    rgb = color[:, :, :3]
    luma = (rgb * np.array([0.299, 0.587, 0.114])).sum(2, keepdims=True)
    desat = luma + (rgb - luma) * 0.25
    # Near-black, cold, wet: the stone reads black, detail only in grazing light.
    diff = np.clip(desat * np.array([0.16, 0.18, 0.22]), 0.0, 1.0)
    arm = np.dstack([ao, np.clip(rough * 0.55, 0.05, 1.0), np.full_like(ao, 0.04)])
    crack = blur(1.0 - disp, 3)
    crack = (crack - crack.min()) / max(1e-6, crack.max() - crack.min())
    veins = vein_mask(crack)
    yy, xx = np.mgrid[:1024, :1024] / 1024.0
    grad = 0.5 + 0.5 * np.sin((xx * 2.1 + yy * 3.7) * math.pi)
    cold = np.array([0.25, 0.85, 1.0])   # cold cyan
    pale = np.array([0.55, 1.0, 0.72])   # pale green
    emis = veins[:, :, None] * (cold[None, None, :] * (1 - grad[:, :, None]) + pale[None, None, :] * grad[:, :, None])

    sets = {
        "black_stone_diff_1k.png": diff, "black_stone_arm_1k.png": arm,
        "black_stone_nor_gl_1k.png": normal[:, :, :3], "black_stone_veinmask_1k.png": veins,
        "black_stone_emissive_1k.png": emis,
    }
    for name, arr in sets.items():
        save_img(arr, os.path.join(TEXDIR, name))
        save_img(arr, os.path.join(WALLTEX, "T_Glebia_" + name))
    make_sky()


def make_sky():
    """Equirect 2048x1024: not our sky. Wrong stars, a second dim large moon."""
    w, h = 2048, 1024
    v = np.linspace(0, 1, h)[:, None]
    zen = np.array([0.012, 0.014, 0.035])
    mid = np.array([0.045, 0.055, 0.10])
    hor = np.array([0.10, 0.11, 0.13])
    sky = np.where(v < 0.55, zen + (mid - zen) * (v / 0.55), mid + (hor - mid) * ((v - 0.55) / 0.45))
    sky = np.repeat(sky[:, None, :], w, axis=1).copy()
    rnd = random.Random(977)
    yy, xx = np.mgrid[:h, :w]

    def star(cx, cy, r, b, tint):
        d2 = (xx - cx) ** 2 + (yy - cy) ** 2
        sky[:] += np.exp(-d2 / max(1.0, r * r))[:, :, None] * (np.array(tint) * b)[None, None, :]

    for _ in range(900):  # ordinary faint stars, only high up
        star(rnd.uniform(0, w), rnd.uniform(0, h * 0.45), rnd.uniform(0.6, 1.4), rnd.uniform(0.05, 0.35), (0.8, 0.9, 1.0))
    for k in range(140):  # wrong: a perfect spiral of evenly spaced stars
        a = k * 0.42
        r = 6 + k * 2.6
        star((640 + r * math.cos(a)) % w, 210 + r * math.sin(a) * 0.55, 1.5, 0.55, (0.9, 0.95, 1.0))
    for ix in range(9):  # wrong: a small exact grid, like a diagram
        for iy in range(4):
            star(1450 + ix * 46, 130 + iy * 46, 1.6, 0.6, (1.0, 0.85, 0.7))
    for _ in range(14):  # wrong: a few stars far too large and red
        star(rnd.uniform(0, w), rnd.uniform(0, h * 0.4), rnd.uniform(2.2, 3.4), 0.5, (1.0, 0.35, 0.25))
    # The second moon: large, dim, pale green-grey, low, with dark blotches.
    cx, cy, r = 1620.0, 330.0, 120.0
    d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    disc = np.clip(1.0 - (d - r) / 6.0, 0, 1) * (d < r + 6)
    blotch = 0.82 + 0.18 * np.sin(xx * 0.021 + np.sin(yy * 0.017) * 3.0)
    moon = np.array([0.42, 0.48, 0.44])[None, None, :] * blotch[:, :, None]
    sky = sky * (1 - disc[:, :, None] * 0.92) + moon * (disc[:, :, None] * 0.92)
    sky += np.exp(-((d - r) ** 2) / 30.0)[:, :, None] * np.array([0.05, 0.07, 0.06])[None, None, :]
    # Our small moon, far away and unremarkable, for contrast.
    d2m = np.sqrt((xx - 420.0) ** 2 + (yy - 150.0) ** 2)
    sky += np.clip(1.0 - (d2m - 16) / 3.0, 0, 1)[:, :, None] * np.array([0.35, 0.36, 0.34])[None, None, :]
    os.makedirs(os.path.dirname(SKYPATH), exist_ok=True)
    # Blender image rows run bottom-up: flip rows so the zenith stays at the top.
    save_img(np.flipud(np.clip(sky, 0, 1)).copy(), SKYPATH)


# ---------------------------------------------------------------- materials

def black_stone_mat():
    m = p.material("black_stone")
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    # Wet black stone: glossy highlights, veins glowing from inside.
    bsdf.inputs["Roughness"].default_value = 0.32
    emis = nt.nodes.new("ShaderNodeTexImage")
    emis.image = bpy.data.images.load(os.path.join(TEXDIR, "black_stone_emissive_1k.png"), check_existing=True)
    emis.image.colorspace_settings.name = "sRGB"
    nt.links.new(emis.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.35
    return m


# ---------------------------------------------------------------- geometry

def tapered_prism(name, height, base_r, tip_r, sides, lean, seed, squash=1.0):
    rnd = random.Random(seed)
    bm_obj = bpy.data.meshes.new(name)
    ob = bpy.data.objects.new(name, bm_obj)
    bpy.context.scene.collection.objects.link(ob)
    import bmesh
    bm = bmesh.new()
    rings = []
    n_rings = 6
    for i in range(n_rings):
        t = i / (n_rings - 1)
        r = base_r * (1 - t) + tip_r * t
        cx = lean[0] * t * t * height
        cy = lean[1] * t * t * height
        ring = []
        for j in range(sides):
            a = 2 * math.pi * j / sides + rnd.uniform(-0.08, 0.08)
            rr = r * (1 + rnd.uniform(-0.16, 0.16))
            ring.append(bm.verts.new((cx + math.cos(a) * rr, cy + math.sin(a) * rr * squash, t * height)))
        rings.append(ring)
    tip = bm.verts.new((lean[0] * height, lean[1] * height, height * 1.04))
    for i in range(n_rings - 1):
        for j in range(sides):
            bm.faces.new((rings[i][j], rings[i][(j + 1) % sides], rings[i + 1][(j + 1) % sides], rings[i + 1][j]))
    for j in range(sides):
        bm.faces.new((rings[-1][j], rings[-1][(j + 1) % sides], tip))
    bm.faces.new(tuple(reversed(rings[0])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(bm_obj)
    bm.free()
    return ob


def join(objs, name):
    p.select_only(objs)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    return ob


def finish(ob, mat, ground=True):
    ob.data.materials.append(mat)
    p.smart_uv(ob, angle=58, margin=0.004)
    p.smooth(ob, 24)
    if ground:
        p.to_ground(ob)
    return ob


def build_shard_small(mat):
    return finish(tapered_prism("t", 0.62, 0.16, 0.035, 7, (0.18, 0.05), 11), mat)


def build_shard(mat):
    return finish(tapered_prism("t", 1.45, 0.30, 0.05, 8, (0.12, -0.08), 23), mat)


def build_spike_cluster(mat):
    parts = []
    for i, (h, r, x, y, lean) in enumerate([
            (2.9, 0.42, 0.0, 0.0, (0.05, 0.02)), (2.1, 0.32, 0.55, 0.18, (0.22, 0.05)),
            (1.7, 0.26, -0.5, 0.28, (-0.2, 0.12)), (1.15, 0.20, 0.28, -0.42, (0.1, -0.2)),
            (0.8, 0.16, -0.33, -0.3, (-0.14, -0.1))]):
        ob = tapered_prism("t", h, r, 0.04, 8, lean, 31 + i)
        ob.location = (x, y, 0)
        parts.append(ob)
    return finish(join(parts, "t"), mat)


def build_monolith(mat):
    bpy.ops.mesh.primitive_cube_add(size=1)
    ob = bpy.context.view_layer.objects.active
    ob.scale = (0.95, 0.36, 3.25)
    bpy.ops.object.transform_apply(scale=True)
    ob.location.z = 1.625
    bev = ob.modifiers.new("bev", "BEVEL")
    bev.width = 0.045
    bev.segments = 2
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    rnd = random.Random(47)
    for v in ob.data.vertices:
        v.co.x += rnd.uniform(-0.018, 0.018)
        v.co.y += rnd.uniform(-0.014, 0.014)
    return finish(ob, mat, ground=False)


def rock_fragment(name, size, seed):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=size)
    ob = bpy.context.view_layer.objects.active
    rnd = random.Random(seed)
    for v in ob.data.vertices:
        n = v.co.normalized()
        v.co = n * size * rnd.uniform(0.60, 1.02)
        v.co.x *= 1.45
        v.co.z *= 0.72
    ob.name = name
    return ob


def build_floating_cluster(mat):
    parts = []
    layout = [(0.72, 0, 0, 0.15), (0.5, 1.45, 0.35, 0.5), (0.44, -1.3, -0.3, 0.35),
              (0.36, 0.6, -1.05, -0.3), (0.3, -0.55, 1.1, -0.45), (0.24, 2.15, -0.6, 0.05)]
    for i, (s, x, y, z) in enumerate(layout):
        ob = rock_fragment("t", s, 71 + i)
        ob.location = (x, y, z)
        ob.rotation_euler = (i * 0.7, i * 1.1, i * 0.4)
        parts.append(ob)
    ob = join(parts, "t")
    # Pivot stays at the cluster centre: it hangs above the wall tops.
    return finish(ob, mat, ground=False)


def build_cracked_arch(mat):
    parts = []
    for s in (-1, 1):  # block pillars, slightly battered, tops at 3.15 m
        bpy.ops.mesh.primitive_cube_add(size=1)
        ob = bpy.context.view_layer.objects.active
        ob.scale = (0.60, 0.52, 3.15)
        bpy.ops.object.transform_apply(scale=True)
        ob.location = (s * 1.48, 0, 1.575)
        bev = ob.modifiers.new("bev", "BEVEL")
        bev.width = 0.03
        bev.segments = 1
        rnd = random.Random(91 if s < 0 else 97)
        for v in ob.data.vertices:
            v.co.x += rnd.uniform(-0.015, 0.015) + (0.03 * s if v.co.z < 0.2 else 0.0)
            v.co.y += rnd.uniform(-0.015, 0.015)
        parts.append(ob)
    # The lintel is broken: two halves, a 0.55 m gap, the right half slipped and tilted.
    for s, tilt, drop in ((-1, 0.035, 0.0), (1, -0.14, 0.17)):
        bpy.ops.mesh.primitive_cube_add(size=1)
        ob = bpy.context.view_layer.objects.active
        ob.scale = (1.28, 0.42, 0.34)
        bpy.ops.object.transform_apply(scale=True)
        ob.location = (s * 0.92, 0, 3.32 - drop)
        ob.rotation_euler = (0, tilt, s * 0.02)
        rnd = random.Random(103 if s < 0 else 109)
        for v in ob.data.vertices:  # the broken ends crumble inward
            if (s < 0 and v.co.x > 0.5) or (s > 0 and v.co.x < -0.5):
                v.co.x -= s * rnd.uniform(0.05, 0.22)
                v.co.z -= rnd.uniform(0.0, 0.1)
        parts.append(ob)
    return finish(join(parts, "t"), mat)


def build_black_pool(mat):
    bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=1.7, depth=0.07)
    ob = bpy.context.view_layer.objects.active
    ob.location.z = 0.035
    rim = []
    rnd = random.Random(127)
    for i in range(11):
        a = 2 * math.pi * i / 11 + rnd.uniform(-0.12, 0.12)
        s = rock_fragment("t", rnd.uniform(0.14, 0.3), 131 + i)
        s.location = (math.cos(a) * 1.62, math.sin(a) * 1.62, 0.03)
        rim.append(s)
    ob = join([ob] + rim, "t")
    return finish(ob, mat)


BUILDERS = {
    "ShardSmall": build_shard_small, "Shard": build_shard, "SpikeCluster": build_spike_cluster,
    "Monolith": build_monolith, "FloatingCluster": build_floating_cluster,
    "CrackedArch": build_cracked_arch, "BlackPool": build_black_pool,
}
LOD_TRIS = (1.0, 0.42, 0.16)


def main():
    args = p.args()
    proof = "preview" in args
    if not os.path.exists(os.path.join(TEXDIR, "black_stone_emissive_1k.png")) or "textures" in args:
        make_textures()
    wanted = [a for a in args if a in BUILDERS] or list(BUILDERS)
    for name in wanted:
        p.reset()
        mat = black_stone_mat()
        objects = []
        for lod in range(1 if proof else 3):
            random.seed(614)
            ob = BUILDERS[name](mat)
            ob.name = name + "_LOD" + str(lod)
            if lod:
                before = p.triangles(ob)
                p.decimate(ob, max(24, int(before * LOD_TRIS[lod])))
            print(name, lod, p.triangles(ob), tuple(round(x, 2) for x in p.dims(ob)))
            objects.append(ob)
        if proof:
            p.preview(objects, "glebia_" + name)
        else:
            staging = os.path.join(p.ROOT, "Temp", "GlebiaExport")
            path = p.export(objects, staging, name)
            dest = os.path.join(p.PROPS, FOLDER, name + ".fbx")
            os.makedirs(os.path.dirname(dest), exist_ok=True)
            os.replace(path, dest)
            print("MOVED", dest)


if __name__ == "__main__":
    main()
