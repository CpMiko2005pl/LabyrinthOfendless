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
    """Thin branching veins, tileable (drawn with wrap copies), kept in cracks.

    v2 (muse26): far fewer, longer veins. Width swells and pinches along each
    walk, brightness fades in and out so a vein dies and resumes (gaps), and
    branches are rare short offshoots. Most of the tile stays bare black, so
    on a wall the veins read as rare accents, not a web.
    """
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

    def walk(x, y, ang, steps, width, v, phase):
        gap = 0
        for i in range(steps):
            ang += rnd.uniform(-0.30, 0.30)
            step = rnd.uniform(4.0, 8.0)
            nx, ny = x + math.cos(ang) * step, y + math.sin(ang) * step
            # Width and brightness breathe along the walk; a gap run hides it.
            swell = 0.55 + 0.45 * math.sin(phase + i * 0.16)
            w = max(1, int(width * swell * (1.0 - 0.45 * i / max(1, steps)) + 0.5))
            fade = max(0.0, math.sin(phase * 1.7 + i * 0.09)) ** 0.6
            if gap > 0:
                gap -= 1
            elif rnd.random() < 0.045:
                gap = rnd.randint(3, 10)
            else:
                sub = max(2, int(step / 1.4))
                for k in range(sub + 1):  # substeps keep the vein a line, not dots
                    splat((x + (nx - x) * k / sub) % s, (y + (ny - y) * k / sub) % s,
                          w, v * (0.25 + 0.75 * fade) * (1.0 - 0.4 * i / max(1, steps)))
            x, y = nx % s, ny % s
            if rnd.random() < 0.02 and width > 1:
                walk(x, y, ang + rnd.choice([-1, 1]) * rnd.uniform(0.5, 1.1),
                     steps // 3, width - 1, v * 0.75, phase + 2.0)

    for _ in range(11):
        walk(rnd.uniform(0, s), rnd.uniform(0, s), rnd.uniform(0, 6.283),
             rnd.randint(70, 150), rnd.choice([2, 2, 3]), rnd.uniform(0.8, 1.0),
             rnd.uniform(0, 6.283))
    mask = blur(mask, 2)
    # Veins live in the stone's cracks and joints, not across flat faces.
    mask *= 0.25 + 0.75 * np.clip(crack * 1.6, 0.0, 1.0)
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
        star((640 + r * math.cos(a)) % w, 210 + r * math.sin(a) * 0.55, 2.0, 0.95, (0.9, 0.95, 1.0))
    for ix in range(9):  # wrong: a small exact grid, like a diagram
        for iy in range(4):
            star(1450 + ix * 46, 130 + iy * 46, 1.8, 0.85, (1.0, 0.85, 0.7))
    for _ in range(14):  # wrong: a few stars far too large and red
        star(rnd.uniform(0, w), rnd.uniform(0, h * 0.4), rnd.uniform(2.2, 3.4), 0.5, (1.0, 0.35, 0.25))
    # The second moon: large, dim, pale green-grey, low, with dark blotches.
    cx, cy, r = 1620.0, 330.0, 120.0
    d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    disc = np.clip(1.0 - (d - r) / 6.0, 0, 1) * (d < r + 6)
    blotch = 0.78 + 0.22 * np.sin(xx * 0.021 + np.sin(yy * 0.017) * 3.0)
    # v2 (muse26): a clearer disc against the black sky, still dim and wrong.
    limb = 0.85 + 0.30 * np.clip(d / r, 0, 1) ** 2
    moon = np.array([0.58, 0.66, 0.60])[None, None, :] * (blotch * limb)[:, :, None]
    sky = sky * (1 - disc[:, :, None] * 0.95) + moon * (disc[:, :, None] * 0.95)
    sky += np.exp(-((d - r) ** 2) / 30.0)[:, :, None] * np.array([0.10, 0.13, 0.11])[None, None, :]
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


# --- v2 obsidian (muse26): fractured, faceted, chipped -------------------
# The first shards read as smooth cones with a texture (coordinator's look
# pass). These builders keep every face flat: rings wander and twist, one or
# two rings step in sharply (a conchoidal shelf), each quad is split on an
# alternating diagonal, and a 1 cm bevel chips the edges so a flashlight
# catches broken rims instead of a lathed silhouette.

def _tri(bm, a, b, c):
    try:
        bm.faces.new((a, b, c))
    except ValueError:
        pass


def fractured_prism(name, height, base_r, tip_r, sides, lean, seed, squash=1.0, snap=False):
    rnd = random.Random(seed)
    mesh = bpy.data.meshes.new(name)
    ob = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(ob)
    import bmesh
    bm = bmesh.new()
    n_rings = 8
    step_rings = {rnd.randint(2, 4), rnd.randint(5, 6)}
    scale = 1.0
    rings = []
    twist = 0.0
    for i in range(n_rings):
        t = i / (n_rings - 1)
        if i in step_rings:
            scale *= rnd.uniform(0.72, 0.84)  # conchoidal shelf: the ring steps in
        twist += rnd.uniform(-0.10, 0.16)
        r = (base_r * (1 - t) + tip_r * t) * scale * (1 + rnd.uniform(-0.10, 0.10))
        cx = lean[0] * t * t * height + rnd.uniform(-0.02, 0.02)
        cy = lean[1] * t * t * height + rnd.uniform(-0.02, 0.02)
        ring = []
        for j in range(sides):
            a = 2 * math.pi * j / sides + twist + rnd.uniform(-0.14, 0.14)
            rr = r * (1 + rnd.uniform(-0.30, 0.30))
            z = t * height + (rnd.uniform(-0.035, 0.035) * height / n_rings if 0 < i < n_rings - 1 else 0.0)
            ring.append(bm.verts.new((cx + math.cos(a) * rr, cy + math.sin(a) * rr * squash, z)))
        rings.append(ring)
    for i in range(n_rings - 1):
        for j in range(sides):
            a, b = rings[i][j], rings[i][(j + 1) % sides]
            c, d = rings[i + 1][(j + 1) % sides], rings[i + 1][j]
            if (i + j) % 2:
                _tri(bm, a, b, c); _tri(bm, a, c, d)
            else:
                _tri(bm, a, b, d); _tri(bm, b, c, d)
    if snap:
        # Snapped off: a shallow broken crater instead of a point.
        cx = sum(v.co.x for v in rings[-1]) / sides
        cy = sum(v.co.y for v in rings[-1]) / sides
        centre = bm.verts.new((cx, cy, height - rnd.uniform(0.03, 0.08)))
        for j in range(sides):
            _tri(bm, rings[-1][j], rings[-1][(j + 1) % sides], centre)
    else:
        tip = bm.verts.new((lean[0] * height + rnd.uniform(-0.03, 0.03),
                            lean[1] * height + rnd.uniform(-0.03, 0.03), height * rnd.uniform(1.02, 1.08)))
        for j in range(sides):
            _tri(bm, rings[-1][j], rings[-1][(j + 1) % sides], tip)
    base = bm.verts.new((0.0, 0.0, 0.0))
    for j in range(sides):
        _tri(bm, rings[0][(j + 1) % sides], rings[0][j], base)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    return ob


def fractured_slab(name, width, height, depth, seed, lean=0.0, top_drops=(0.0, 0.05, 0.16, 0.03),
                   groove_col=1):
    """A standing slab that is broken stone, not a box: a 4x7 grid front and
    back with wandering columns, a fracture groove down one column, a top
    edge broken at a different height over every column, triangulated flat."""
    rnd = random.Random(seed)
    mesh = bpy.data.meshes.new(name)
    ob = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(ob)
    import bmesh
    bm = bmesh.new()
    cols = (-0.50, -0.17, 0.15, 0.50)
    rows = 7

    # The side edges wander as they climb and one side takes a bitten notch,
    # so no silhouette edge runs straight for the slab's whole height.
    edge_l = [0.0]
    edge_r = [0.0]
    for i in range(1, rows):
        edge_l.append(edge_l[-1] + rnd.uniform(-0.035, 0.045))
        edge_r.append(edge_r[-1] + rnd.uniform(-0.045, 0.035))
    notch_row = rnd.randint(2, 4)
    notch_side = rnd.choice([0, 3])

    def grid(front):
        g = []
        for i in range(rows):
            t = i / (rows - 1)
            row = []
            for j, cx in enumerate(cols):
                h = height if i < rows - 1 else height * (1.0 - top_drops[j])
                x = cx * width * (1.0 - 0.10 * t) + (rnd.uniform(-0.018, 0.018) if 0 < j < 3 else 0.0)
                if j == 0:
                    x += edge_l[i] + (0.10 if i == notch_row and notch_side == 0 else 0.0)
                if j == 3:
                    x += edge_r[i] - (0.10 if i == notch_row and notch_side == 3 else 0.0)
                z = (depth * 0.5 if front else -depth * 0.5)
                if front:
                    z += 0.04 * math.sin(t * 2.6 + j * 1.3) + rnd.uniform(-0.02, 0.02)
                    if j == groove_col and 0 < i < rows - 1:
                        z -= 0.045  # the fracture groove the veins follow
                else:
                    z += rnd.uniform(-0.008, 0.008)
                y = t * h if i < rows - 1 else h
                x += lean * y
                row.append(bm.verts.new((x, z, y)))
            g.append(row)
        return g

    f, b = grid(True), grid(False)

    def sheet(g, flip):
        for i in range(rows - 1):
            for j in range(3):
                a, bb, c, d = g[i][j], g[i][j + 1], g[i + 1][j + 1], g[i + 1][j]
                if flip:
                    _tri(bm, a, c, bb); _tri(bm, a, d, c)
                else:
                    _tri(bm, a, bb, c); _tri(bm, a, c, d)

    sheet(f, False)
    sheet(b, True)
    for i in range(rows - 1):  # sides
        for g0, g1, j in ((f, b, 0), (b, f, 3)):
            _tri(bm, g0[i][j], g1[i][j], g1[i + 1][j]); _tri(bm, g0[i][j], g1[i + 1][j], g0[i + 1][j])
    for j in range(3):  # broken top and the foot
        _tri(bm, f[-1][j], b[-1][j], b[-1][j + 1]); _tri(bm, f[-1][j], b[-1][j + 1], f[-1][j + 1])
        _tri(bm, f[0][j], b[0][j + 1], b[0][j]); _tri(bm, f[0][j], f[0][j + 1], b[0][j + 1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    return ob


def finish_flat(ob, mat, ground=True):
    """Like finish(), but obsidian: a small bevel chips every edge and the
    shading stays faceted (sharp from 8 degrees)."""
    ob.data.materials.append(mat)
    p.select_only(ob)
    bev = ob.modifiers.new("chip", "BEVEL")
    bev.width = 0.009
    bev.segments = 1
    bev.limit_method = "ANGLE"
    bpy.ops.object.modifier_apply(modifier=bev.name)
    p.smart_uv(ob, angle=42, margin=0.004)
    p.smooth(ob, 8)
    if ground:
        p.to_ground(ob)
    return ob


def build_shard_small(mat):
    return finish_flat(fractured_prism("t", 0.62, 0.16, 0.035, 7, (0.18, 0.05), 11), mat)


def build_shard(mat):
    return finish_flat(fractured_prism("t", 1.45, 0.30, 0.05, 8, (0.12, -0.08), 23), mat)


def _spike(h, r, x, y, lean, seed, sides=8, snap=False, squash=1.0):
    ob = fractured_prism("t", h, r, 0.04, sides, lean, seed, squash=squash, snap=snap)
    ob.location = (x, y, 0)
    return ob


def build_spike_cluster(mat):
    parts = [_spike(h, r, x, y, lean, 31 + i, snap=(i == 3))
             for i, (h, r, x, y, lean) in enumerate([
                 (2.9, 0.42, 0.0, 0.0, (0.05, 0.02)), (2.1, 0.32, 0.55, 0.18, (0.22, 0.05)),
                 (1.7, 0.26, -0.5, 0.28, (-0.2, 0.12)), (1.15, 0.20, 0.28, -0.42, (0.1, -0.2)),
                 (0.8, 0.16, -0.33, -0.3, (-0.14, -0.1))])]
    return finish_flat(join(parts, "t"), mat)


def build_spike_fan(mat):
    # A broken crown: seven spikes fanning out of one knotted base.
    parts = [_spike(2.95, 0.40, 0.0, 0.0, (0.02, 0.0), 211)]
    for i, (ang, h, r) in enumerate([(0.3, 2.2, 0.30), (1.4, 1.9, 0.27), (2.6, 2.4, 0.31),
                                     (3.7, 1.5, 0.23), (4.8, 2.0, 0.28), (5.6, 1.2, 0.20)]):
        lean = (math.cos(ang) * 0.30, math.sin(ang) * 0.30)
        parts.append(_spike(h, r, math.cos(ang) * 0.34, math.sin(ang) * 0.30, lean, 220 + i,
                            snap=(i == 2)))
    return finish_flat(join(parts, "t"), mat)


def build_spike_broken(mat):
    # One survivor, snapped stumps, and the fallen spike lying across the foot.
    parts = [_spike(2.85, 0.41, -0.25, 0.05, (-0.06, 0.03), 311),
             _spike(1.05, 0.33, 0.42, 0.22, (0.05, 0.0), 312, snap=True),
             _spike(0.65, 0.26, 0.05, -0.38, (0.0, -0.05), 313, snap=True),
             _spike(1.5, 0.24, 0.55, -0.25, (0.18, -0.10), 314)]
    fallen = fractured_prism("t", 1.7, 0.26, 0.05, 8, (0.05, 0.0), 315)
    fallen.rotation_euler = (math.radians(96), 0.0, math.radians(38))
    fallen.location = (0.35, -0.55, 0.10)
    parts.append(fallen)
    return finish_flat(join(parts, "t"), mat)


def build_monolith(mat):
    return finish_flat(fractured_slab("t", 0.98, 3.25, 0.38, 47), mat)


def build_monolith_lean(mat):
    return finish_flat(fractured_slab("t", 1.02, 3.10, 0.42, 53, lean=0.07,
                                      top_drops=(0.22, 0.10, 0.02, 0.07), groove_col=2), mat)


def build_monolith_split(mat):
    left = fractured_slab("t", 0.58, 3.25, 0.38, 59, top_drops=(0.02, 0.08, 0.13, 0.20),
                          groove_col=1)
    left.location = (-0.24, 0, 0)
    right = fractured_slab("t", 0.40, 2.85, 0.36, 61, lean=-0.03,
                           top_drops=(0.18, 0.10, 0.04, 0.01), groove_col=2)
    right.location = (0.30, 0.02, 0)
    right.rotation_euler = (0, 0, math.radians(-2.5))
    return finish_flat(join([left, right], "t"), mat)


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
    "SpikeFan": build_spike_fan, "SpikeBroken": build_spike_broken,
    "Monolith": build_monolith, "MonolithLean": build_monolith_lean,
    "MonolithSplit": build_monolith_split,
    "FloatingCluster": build_floating_cluster,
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
