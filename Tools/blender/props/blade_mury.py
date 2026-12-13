"""Blade Mury (Pale Walls) props: bone piles, ossuary panel, pale flowers,
sarcophagi, shrine stele, chalk drifts and hanging cloth strips.
Blender 5.1 -b -P Tools/blender/props/blade_mury.py -- [preview|Name ...]
Without arguments it exports every model (LOD0/1/2 in one FBX each) to
Assets/_Project/Models/Props/BladeMury/. With 'preview' it renders Cycles
control images to $PROPS_SCRATCH instead. X along the wall, -Y towards the
viewer (Unity +Z), ground at Z=0, pivot at ground centre (panel/stele/cloth:
pivot at ground centre, back flush at +Y).
Textures are built once from CC0 scans already in the repo (see make_textures).
"""
import os
import sys
import random
from math import sin, cos, pi, atan2, sqrt

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import proplib as p  # noqa: E402

FOLDER = "BladeMury"
TEXDIR = os.path.join(p.PROPS, FOLDER, "textures")
_orig_tex_path = p.tex_path


def texture(set_name, kind):
    if set_name in ("white_stone", "chalk", "chalkdust"):
        return os.path.join(TEXDIR, f"{set_name}_{kind}_1k.jpg")
    if set_name == "pale_cloth":
        return os.path.join(p.PROPS, "HunterQuarter", "textures", f"rough_linen_{kind}_1k.jpg")
    if set_name == "flower":
        return os.path.join(TEXDIR, f"flower_{kind}_1k.png")
    if set_name == "remains_skeleton":
        return os.path.join(p.PROPS, "Generated", "remains", "textures",
                            f"remains_skeleton_{kind}_1k.png")
    return _orig_tex_path(set_name, kind)


p.tex_path = texture

# ---------------------------------------------------------------- textures

def _load_scaled(path, size=1024):
    img = bpy.data.images.load(path)
    img.scale(size, size)
    arr = np.array(img.pixels[:], dtype=np.float32).reshape(size, size, 4)
    bpy.data.images.remove(img)
    return arr


def _save(arr, path, fmt="JPEG"):
    size = arr.shape[0]
    img = bpy.data.images.new(os.path.basename(path), size, size, alpha=True)
    img.pixels[:] = np.clip(arr, 0, 1).ravel()
    img.filepath_raw = path
    img.file_format = fmt
    img.save()
    bpy.data.images.remove(img)
    print("TEXTURE", path)


def make_textures():
    os.makedirs(TEXDIR, exist_ok=True)
    stone = os.path.join(p.ROOT, "Assets", "_Project", "Textures", "Stone",
                         "large_sandstone_blocks_01")
    diff_path = os.path.join(TEXDIR, "white_stone_diff_1k.jpg")
    if not os.path.exists(diff_path):
        diff = _load_scaled(os.path.join(stone, "large_sandstone_blocks_01_diff_2k.jpg"))
        grey = diff[:, :, :3].mean(axis=2, keepdims=True)
        # Bleached white stone: most colour gone, brighter, faint warm-grey kept.
        diff[:, :, :3] = np.clip((grey * 0.72 + diff[:, :, :3] * 0.28) * 1.22 + 0.06, 0, 1)
        _save(diff, diff_path)
        for kind, src in (("nor_gl", "large_sandstone_blocks_01_nor_gl_2k.jpg"),
                          ("arm", "large_sandstone_blocks_01_arm_2k.jpg")):
            _save(_load_scaled(os.path.join(stone, src)),
                  os.path.join(TEXDIR, f"white_stone_{kind}_1k.jpg"))
        chalk = diff.copy()
        grey = chalk[:, :, :3].mean(axis=2, keepdims=True)
        chalk[:, :, :3] = np.clip((grey * 0.85 + chalk[:, :, :3] * 0.15) * 1.28 + 0.10, 0, 1)
        _save(chalk, os.path.join(TEXDIR, "chalk_diff_1k.jpg"))
        for kind in ("nor_gl", "arm"):
            _save(_load_scaled(os.path.join(TEXDIR, f"white_stone_{kind}_1k.jpg")),
                  os.path.join(TEXDIR, f"chalk_{kind}_1k.jpg"))
    # Chalk dust for the drifts (muse27): the stone scan blurred hard (64 px and
    # back) so no block joints survive, then bleached like the chalk.
    dust_path = os.path.join(TEXDIR, "chalkdust_diff_1k.jpg")
    if not os.path.exists(dust_path):
        def blurred(src):
            img = bpy.data.images.load(src)
            img.scale(128, 128)
            img.scale(1024, 1024)
            arr = np.array(img.pixels[:], dtype=np.float32).reshape(1024, 1024, 4)
            bpy.data.images.remove(img)
            return arr
        diff = blurred(os.path.join(TEXDIR, "white_stone_diff_1k.jpg"))
        grey = diff[:, :, :3].mean(axis=2, keepdims=True)
        diff[:, :, :3] = np.clip((grey * 0.9 + diff[:, :, :3] * 0.1) * 1.10 + 0.08, 0, 1)
        _save(diff, dust_path)
        for kind in ("nor_gl", "arm"):
            _save(blurred(os.path.join(TEXDIR, f"white_stone_{kind}_1k.jpg")),
                  os.path.join(TEXDIR, f"chalkdust_{kind}_1k.jpg"))
    flower_path = os.path.join(TEXDIR, "flower_diff_1k.png")
    if not os.path.exists(flower_path):
        # Realistic generated specimen (flower_source.png, see ASSETS.md) on black:
        # crop to the plant, then turn the black ground into alpha by luminance.
        src = bpy.data.images.load(os.path.join(TEXDIR, "flower_source.png"))
        w, h = src.size
        arr = np.array(src.pixels[:], dtype=np.float32).reshape(h, w, 4)
        bpy.data.images.remove(src)
        lum = arr[:, :, :3].max(axis=2)
        cols = np.where(lum.max(axis=0) > 0.04)[0]
        cx = (cols.min() + cols.max()) / 2 / w
        crop = int(h * 0.92)
        x0 = int(np.clip(cx * w - crop / 2, 0, w - crop))
        arr = arr[int(h * 0.03):int(h * 0.95), x0:x0 + crop]
        img = bpy.data.images.new("flower_crop", arr.shape[1], arr.shape[0], alpha=True)
        img.pixels[:] = arr.ravel()
        img.scale(1024, 1024)
        arr = np.array(img.pixels[:], dtype=np.float32).reshape(1024, 1024, 4)
        bpy.data.images.remove(img)
        lum = arr[:, :, :3].max(axis=2)
        alpha = np.clip((lum - 0.03) / 0.10, 0, 1)
        arr[:, :, :3] = arr[:, :, :3] / np.maximum(alpha[:, :, None], 0.35)
        arr[:, :, 3] = alpha
        _save(arr, flower_path, "PNG")
        s = 1024
        flat = np.zeros((s, s, 4), dtype=np.float32)
        flat[:, :, 0], flat[:, :, 1], flat[:, :, 2], flat[:, :, 3] = 0.5, 0.5, 1.0, 1.0
        _save(flat, os.path.join(TEXDIR, "flower_nor_gl_1k.png"), "PNG")
        arm = np.zeros((s, s, 4), dtype=np.float32)
        arm[:, :, 1], arm[:, :, 3] = 0.92, 1.0  # AO 0, roughness high, metallic 0
        arm[:, :, 0] = 1.0
        _save(arm, os.path.join(TEXDIR, "flower_arm_1k.png"), "PNG")


def flower_material():
    name = "flower"
    if name in p._mats:
        return p._mats[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    tex = m.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(texture("flower", "diff"), check_existing=True)
    m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    m.node_tree.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])
    bsdf.inputs["Roughness"].default_value = 0.9
    try:
        m.surface_render_method = "DITHERED"
    except Exception:
        pass
    p._mats[name] = m
    return m


# ---------------------------------------------------------------- helpers

def box(name, cx, cy, cz, sx, sy, sz, mat, rot_z=0.0):
    bpy.ops.mesh.primitive_cube_add(location=(cx, cy, cz))
    ob = bpy.context.active_object
    ob.name = name
    ob.scale = (sx / 2, sy / 2, sz / 2)
    if rot_z:
        ob.rotation_euler.z = rot_z
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    ob.data.materials.append(p.material(mat))
    return ob


def join_all(name, objs, mat_names):
    # Each input object uses exactly one material: mat_names[i]. Face indices are
    # remapped to that slot before the join so stone stays stone and bone stays bone.
    index_of = {mn: i for i, mn in enumerate(mat_names)}
    for o in objs:
        slot = o.data.materials[0].name.split(".")[0] if o.data.materials else mat_names[0]
        idx = index_of.get(slot, 0)
        for poly in o.data.polygons:
            poly.material_index = idx
    p.select_only(objs)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    ob = bpy.context.active_object
    ob.name = name
    ob.data.materials.clear()
    for mn in mat_names:
        ob.data.materials.append(flower_material() if mn == "flower" else p.material(mn))
    return ob


def finish(ob, tris, angle=66):
    if tris:
        p.decimate(ob, tris)
    p.smart_uv(ob, angle, 0.004)
    p.smooth(ob, 70)
    return ob


def import_part(rel, decimate_to=None):
    path = os.path.join(p.PROPS, rel)
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    objs = [o for o in bpy.context.scene.objects if o not in before and o.type == "MESH"]
    if not objs:
        raise RuntimeError("no mesh in " + path)
    p.select_only(objs)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    # Bake the FBX node transform (100x scale, -90 X) into the mesh, else
    # place() moves the mesh data while the object itself stays behind.
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    ob = bpy.context.view_layer.objects.active
    if decimate_to:
        p.decimate(ob, decimate_to)
    p.to_ground(ob)  # imported FBX parts carry their own origin; centre on ground
    return ob


def place(ob, x, y, z, rot_z=0.0, rot_x=0.0, scale=1.0):
    from mathutils import Matrix
    m = Matrix.Translation((x, y, z)) @ Matrix.Rotation(rot_z, 4, "Z") \
        @ Matrix.Rotation(rot_x, 4, "X") @ Matrix.Scale(scale, 4)
    p.transform(ob, m)
    return ob


def worn_box(name, cx, cy, cz, sx, sy, sz, mat, rnd, bevel=0.012):
    # A stone block with softened, chipped edges: bevel first, then a whisper of
    # vertex noise, so no frame of the ossuary reads as a raw primitive.
    ob = box(name, cx, cy, cz, sx, sy, sz, mat)
    mod = ob.modifiers.new("bev", "BEVEL")
    mod.width = bevel
    mod.segments = 2
    p.select_only(ob)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    for v in ob.data.vertices:
        v.co.x += rnd.uniform(-0.0035, 0.0035)
        v.co.y += rnd.uniform(-0.0035, 0.0035)
        v.co.z += rnd.uniform(-0.0035, 0.0035)
    ob.rotation_euler = (rnd.uniform(-0.004, 0.004), rnd.uniform(-0.004, 0.004),
                         rnd.uniform(-0.006, 0.006))
    bpy.ops.object.transform_apply(rotation=True)
    return ob


def import_named(rel, suffix, decimate_to=None):
    # Like import_part but keeps only the object whose name ends in suffix: the
    # generated remains FBX carry all three LODs side by side.
    path = os.path.join(p.PROPS, rel)
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.context.scene.objects if o not in before]
    keep = [o for o in new if o.type == "MESH" and o.name.split(".")[0].endswith(suffix)]
    if not keep:
        raise RuntimeError("no " + suffix + " in " + path)
    ob = keep[0]
    for o in new:
        if o is not ob:
            bpy.data.objects.remove(o, do_unlink=True)
    p.select_only([ob])
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if decimate_to:
        p.decimate(ob, decimate_to)
    p.to_ground(ob)
    return ob


# ---------------------------------------------------------------- builders
# Each returns the LOD0..2 objects for one model; 'lod' is set while building.

lod = 0


def bone_pile(radius, count, skulls, seed):
    rnd = random.Random(seed + lod * 17)
    parts = []
    skull_tris = [900, 450, 180][lod]
    for i in range(count):
        kind = ("femur", "rib", "femur", "rib", "rib")[i % 5]
        rel = "bones/bone_femur.fbx" if kind == "femur" else "bones/bone_rib.fbx"
        ob = import_part(rel, [700, 350, 140][lod] if kind == "femur" else None)
        a = rnd.uniform(0, 2 * pi)
        r = radius * (0.25 + 0.7 * rnd.random())
        place(ob, r * cos(a), r * sin(a), 0.02 + 0.025 * i / max(1, count),
              rot_z=rnd.uniform(0, 2 * pi), scale=rnd.uniform(0.85, 1.1))
        parts.append(ob)
    for i in range(skulls):
        ob = import_part("skull/skull.fbx", skull_tris)
        a = rnd.uniform(0, 2 * pi)
        r = radius * 0.55 * rnd.random()
        place(ob, r * cos(a), r * sin(a), 0.05 + 0.03 * i,
              rot_z=rnd.uniform(0, 2 * pi), rot_x=rnd.uniform(-0.4, 0.4))
        parts.append(ob)
    ob = join_all("pile", parts, ["bone"])
    p.to_ground(ob)
    return ob


def _niche_skulls(rnd, bones, cx, z0, n, upper=True):
    # A stack of skulls deep in one niche: a row on the shelf, some above.
    per = [450, 220, 100][lod]
    row = min(n, 3)
    for i in range(row):
        sk = import_part("skull/skull.fbx", per)
        x = cx + (i - (row - 1) / 2) * 0.20 + rnd.uniform(-0.015, 0.015)
        place(sk, x, rnd.uniform(0.02, 0.06), z0, rot_z=rnd.uniform(-0.18, 0.18),
              rot_x=rnd.uniform(-0.08, 0.22), scale=rnd.uniform(1.18, 1.32))
        bones.append(sk)
    if upper and n > row:
        for i in range(n - row):
            sk = import_part("skull/skull.fbx", per)
            x = cx + (i - (n - row - 1) / 2) * 0.20 + rnd.uniform(-0.02, 0.02)
            place(sk, x, rnd.uniform(0.05, 0.08), z0 + 0.20, rot_z=rnd.uniform(-0.3, 0.3),
                  rot_x=rnd.uniform(0.0, 0.35), scale=rnd.uniform(1.15, 1.28))
            bones.append(sk)


def _niche_femurs(rnd, bones, cx, z0, layers=3):
    # Long bones laid lengthwise in a bundle, ends uneven.
    per = [220, 110, 60][lod]
    for layer in range(layers):
        for depth_i, y in enumerate((-0.05, 0.06)):
            if layer == layers - 1 and depth_i == 1 and rnd.random() < 0.5:
                continue
            ob = import_part("bones/bone_femur.fbx", per)
            place(ob, cx + rnd.uniform(-0.04, 0.04), y + rnd.uniform(-0.01, 0.01),
                  z0 + layer * 0.062, rot_z=rnd.uniform(-0.13, 0.13),
                  scale=rnd.uniform(0.92, 1.05))
            bones.append(ob)


def _niche_ribs(rnd, bones, cx, z0):
    per = [200, 120, 60][lod]
    for i in range(4):
        ob = import_part("bones/bone_rib.fbx", per)
        place(ob, cx - 0.12 + i * 0.08, rnd.uniform(0.0, 0.05), z0 + 0.02,
              rot_z=rnd.uniform(-0.15, 0.15), rot_x=rnd.uniform(1.05, 1.35),
              scale=rnd.uniform(1.2, 1.45))
        bones.append(ob)


def ossuary_panel(variant=0):
    # A wall ossuary with real depth (muse27): worn stone frame 0.42 m deep,
    # niches 0.37 m deep with skulls and long bones stacked back in shadow,
    # some niches empty and one skull fallen out at the foot. Front is -Y,
    # back plate at +Y; placement sinks only the back plate into the wall.
    rnd = random.Random(410 + variant * 131 + lod * 7)
    stone = [worn_box("back", 0, 0.185, 1.15, 2.40, 0.05, 2.30, "white_stone", rnd),
             worn_box("jambL", -1.10, 0.0, 1.15, 0.20, 0.42, 2.30, "white_stone", rnd),
             worn_box("jambR", 1.10, 0.0, 1.15, 0.20, 0.42, 2.30, "white_stone", rnd),
             worn_box("lintel", 0, 0.0, 2.18, 2.40, 0.42, 0.24, "white_stone", rnd),
             worn_box("sill", 0, -0.03, 0.10, 2.46, 0.48, 0.20, "white_stone", rnd)]
    cells = []  # (centre x, shelf-top z, kind)
    if variant == 0:  # 3 x 3 niches
        for x in (-0.34, 0.34):
            stone.append(worn_box("div", x, -0.02, 1.13, 0.10, 0.35, 1.86, "white_stone", rnd))
        for zc in (0.775, 1.395):
            stone.append(worn_box("shelf", 0, -0.02, zc, 2.0, 0.35, 0.09, "white_stone", rnd))
        kinds = ["skulls", "femurs", "skulls",
                 "femurs", "empty", "ribs",
                 "skull1", "skulls", "femurs"]
        for r, z0 in enumerate((0.20, 0.82, 1.44)):
            for c, cx in enumerate((-0.665, 0.0, 0.665)):
                cells.append((cx, z0, kinds[r * 3 + c]))
    elif variant == 1:  # 2 x 4 wide shelves
        stone.append(worn_box("div", 0, -0.02, 1.13, 0.10, 0.35, 1.86, "white_stone", rnd))
        for zc in (0.605, 1.055, 1.505):
            stone.append(worn_box("shelf", 0, -0.02, zc, 2.0, 0.35, 0.09, "white_stone", rnd))
        kinds = ["femurs", "femurs", "empty", "femurs", "femurs", "ribs", "skullrow", "skullrow"]
        for r, z0 in enumerate((0.20, 0.65, 1.10, 1.55)):
            for c, cx in enumerate((-0.50, 0.50)):
                cells.append((cx, z0, kinds[r * 2 + c]))
    else:  # loculus below, 3 x 2 small niches above
        stone.append(worn_box("shelf", 0, -0.02, 0.905, 2.0, 0.35, 0.09, "white_stone", rnd))
        stone.append(worn_box("shelf", 0, -0.02, 1.505, 2.0, 0.35, 0.09, "white_stone", rnd))
        for x in (-0.34, 0.34):
            stone.append(worn_box("div", x, -0.02, 1.48, 0.10, 0.35, 1.06, "white_stone", rnd))
        kinds = ["skulls", "empty", "femurs", "femurs", "skulls", "ribs"]
        for r, z0 in enumerate((0.95, 1.55)):
            for c, cx in enumerate((-0.665, 0.0, 0.665)):
                cells.append((cx, z0, kinds[r * 3 + c]))
    frame = join_all("frame", stone, ["white_stone"])
    p.smart_uv(frame, 66, 0.004)
    bones = []
    for cx, z0, kind in cells:
        if kind == "skulls":
            _niche_skulls(rnd, bones, cx, z0, rnd.randint(4, 5))
        elif kind == "skullrow":
            _niche_skulls(rnd, bones, cx, z0, 3, upper=False)
        elif kind == "skull1":
            _niche_skulls(rnd, bones, cx + 0.12, z0, 1, upper=False)
        elif kind == "femurs":
            _niche_femurs(rnd, bones, cx, z0)
        elif kind == "ribs":
            _niche_ribs(rnd, bones, cx, z0)
            _niche_skulls(rnd, bones, cx - 0.18, z0, 1, upper=False)
    # Fallen out: a skull and a femur on the ground at the panel's foot.
    sk = import_part("skull/skull.fbx", [450, 220, 100][lod])
    place(sk, -0.55 + variant * 0.4, -0.42, 0.05, rot_z=rnd.uniform(0, 3.0),
          rot_x=1.35, scale=1.25)
    bones.append(sk)
    fm = import_part("bones/bone_femur.fbx", [220, 110, 60][lod])
    place(fm, 0.35 - variant * 0.3, -0.38, 0.0, rot_z=rnd.uniform(-0.5, 0.5))
    bones.append(fm)
    bone_ob = join_all("panelbones", bones, ["bone"])
    objs = [frame, bone_ob]
    mats = ["white_stone", "bone"]
    if variant == 2:
        # The whole generated skeleton on its side on the loculus shelf:
        # length (local Y) along the wall, shoulder width turned upright.
        from mathutils import Matrix
        skel = import_named("Generated/remains/remains_skeleton.fbx", f"_LOD{lod}",
                            [5500, 2600, None][lod])
        m = Matrix.Rotation(pi / 2, 4, "X") @ Matrix.Rotation(pi / 2, 4, "Z")
        p.transform(skel, m)
        p.to_ground(skel)
        place(skel, 0, 0.03, 0.20, scale=0.96)
        objs.append(skel)
        mats.append("remains_skeleton")
    return join_all("ossuary", objs, mats)


def pale_flowers():
    # A recognisable clump (muse27): taller denser stems, larger heads, and the
    # motif made literal - the flowers grow out of a half-buried skull and two
    # crossed long bones at the base of every clump.
    rnd = random.Random(7 + lod)
    mb = p.MB()
    n = [17, 12, 8][lod]
    heads = []
    for i in range(n):
        a = rnd.uniform(0, 2 * pi)
        r = 0.34 * rnd.random()
        x, y = r * cos(a), r * sin(a)
        h = rnd.uniform(0.36, 0.64)
        lean = rnd.uniform(-0.05, 0.05)
        pts = [(x, y, 0), (x + lean, y + rnd.uniform(-0.03, 0.03), h * 0.6),
               (x + lean * 1.6, y, h)]
        mb.sweep(pts, p.prof_round(5, 0.007), up=p.V(0, 0, 1), group="stem")
        heads.append((x + lean * 1.6, y, h))
    mb.pack()
    stems = mb.obj("stems", ["bone"])  # pale stems take the bone material in Unity (own slot below)
    stems.data.materials.clear()
    stems.data.materials.append(p.material("pale_cloth"))
    cards = []
    for (x, y, h) in heads:
        for k in range(2):
            bpy.ops.mesh.primitive_plane_add(size=1, location=(x, y, h + 0.09))
            card = bpy.context.active_object
            card.scale = (0.20, 0.34, 1.0)
            card.rotation_euler = (pi / 2, 0, k * pi / 2 + rnd.uniform(-0.3, 0.3))
            bpy.ops.object.transform_apply(scale=True, rotation=True)
            card.data.materials.append(flower_material())
            cards.append(card)
    bones = []
    sk = import_part("skull/skull.fbx", [600, 300, 130][lod])
    place(sk, 0.10, -0.10, -0.055, rot_z=rnd.uniform(-0.25, 0.25), rot_x=0.05, scale=1.15)
    bones.append(sk)
    for i, sgn in enumerate((-1, 1)):
        fm = import_part("bones/bone_femur.fbx", [300, 150, 70][lod])
        place(fm, -0.04 * sgn, 0.08 - 0.16 * i, 0.035 * i,
              rot_z=sgn * rnd.uniform(0.35, 0.6))
        bones.append(fm)
    bone_ob = join_all("flowerbones", bones, ["bone"])
    out = join_all("flowers", [stems] + cards + [bone_ob], ["pale_cloth", "flower", "bone"])
    p.to_ground(out)
    return out


def sarcophagus(open_lid):
    parts = [
        box("plinth", 0, 0, 0.07, 2.35, 1.10, 0.14, "white_stone"),
        box("body", 0, 0, 0.48, 2.2, 0.95, 0.68, "white_stone"),
        box("rim", 0, 0, 0.84, 2.28, 1.02, 0.06, "white_stone"),
    ]
    if open_lid:
        parts.append(box("inner", 0, 0, 0.80, 1.95, 0.72, 0.05, "chalk"))
        for sx in (-1, 1):
            parts.append(box("troughside", sx * 1.06, 0, 0.93, 0.08, 0.95, 0.24, "white_stone"))
        for sy in (-1, 1):
            parts.append(box("troughend", 0, sy * 0.44, 0.93, 2.05, 0.07, 0.24, "white_stone"))
        lid = box("lid", 0.55, -1.05, 0.30, 2.25, 0.98, 0.16, "white_stone", rot_z=0.12)
        parts.append(lid)
    else:
        parts.append(box("lid", 0, 0, 0.97, 2.25, 0.98, 0.20, "white_stone"))
        parts.append(box("lidtop", 0, 0, 1.10, 1.9, 0.7, 0.08, "white_stone"))
    ob = join_all("sarc", parts, ["white_stone", "chalk"] if open_lid else ["white_stone"])
    p.to_ground(ob)
    return ob


def shrine_stele():
    parts = [
        box("base", 0, 0, 0.10, 1.15, 0.55, 0.20, "white_stone"),
        box("stele", 0, 0.05, 1.05, 0.95, 0.28, 1.75, "white_stone"),
        box("cap", 0, 0.05, 1.97, 1.05, 0.36, 0.10, "white_stone"),
    ]
    ob = join_all("stele", parts, ["white_stone"])
    # Veiled figure in shallow relief on the front face (-Y): flattened metaball figure.
    els = [
        p.ellipsoid((0, -0.115, 1.62), 0.16, 0.85, 0.28, 1.0),          # head under veil
        p.capsule((0, -0.115, 1.55), (0, -0.115, 0.95), 0.20),          # shoulders and body
        p.ellipsoid((0, -0.115, 0.62), 0.24, 1.05, 0.30, 0.85),         # widening hem
    ]
    # Flatten in Y by scaling the ellipsoid radii through size factors above; build and squash.
    fig = p.metaball_mesh("relief", els, res=0.008)
    from mathutils import Matrix
    p.transform(fig, Matrix.Diagonal((1.0, 0.35, 1.0, 1.0)))
    fig.data.materials.append(p.material("chalk"))
    out = join_all("shrine", [ob, fig], ["white_stone", "chalk"])
    return out


def _drift_lobe(rnd, cx, cy, rx, ry, h, seed):
    # One soft mound of dust: an irregular lobed outline (angle noise pushes
    # the rim in and out), a domed top that feathers to nothing at the edge.
    bpy.ops.mesh.primitive_uv_sphere_add(segments=[40, 26, 16][lod],
                                         ring_count=[20, 13, 8][lod],
                                         location=(cx, cy, 0.0))
    ob = bpy.context.active_object
    bpy.ops.object.transform_apply(location=True)
    phases = [rnd.uniform(0, 6.28) for _ in range(3)]
    for v in ob.data.vertices:
        x, y, z = v.co.x - cx, v.co.y - cy, v.co.z
        ang = atan2(y, x)
        lobe = 1 + 0.22 * sin(3 * ang + phases[0]) + 0.14 * sin(5 * ang + phases[1]) \
            + 0.09 * sin(9 * ang + phases[2]) + rnd.uniform(-0.02, 0.02)
        nx, ny = x * rx * lobe, y * ry * lobe
        rn = sqrt((nx / max(rx, 1e-5)) ** 2 + (ny / max(ry, 1e-5)) ** 2)
        top = max(z, 0.0)
        nz = -0.035 if z <= 0 else h * (top ** 0.9) * max(0.0, 1 - 0.55 * rn * rn) \
            + 0.014 * sin(nx * 11 + seed) * cos(ny * 9) * top
        v.co.x, v.co.y, v.co.z = cx + nx, cy + ny, nz
    ob.data.materials.append(p.material("chalkdust"))
    return ob


def dust_drift():
    # Overlapping lobes instead of one ellipse (muse27), in the blurred
    # chalkdust surface so no stone joints show through.
    rnd = random.Random(3 + lod)
    parts = [_drift_lobe(rnd, 0, 0, 0.82, 0.50, 0.13, 1.0),
             _drift_lobe(rnd, 0.66, 0.20, 0.44, 0.30, 0.07, 2.0),
             _drift_lobe(rnd, -0.62, -0.16, 0.38, 0.26, 0.06, 3.0),
             _drift_lobe(rnd, 0.12, -0.40, 0.32, 0.20, 0.04, 4.0),
             _drift_lobe(rnd, 1.02, -0.28, 0.20, 0.14, 0.025, 5.0),
             _drift_lobe(rnd, -0.95, 0.30, 0.17, 0.12, 0.02, 6.0)]
    ob = join_all("drift", parts, ["chalkdust"])
    p.to_ground(ob)
    return ob


def cloth_strips():
    parts = [box("bar", 0, 0, 1.92, 1.5, 0.09, 0.09, "white_stone")]
    for x in (-0.62, 0.62):
        parts.append(box("corbel", x, 0.10, 1.82, 0.14, 0.28, 0.14, "white_stone"))
    frame = join_all("frame", parts, ["white_stone"])
    strips = []
    rnd = random.Random(9 + lod)
    rows = [8, 6, 4][lod]
    for i, x in enumerate(np.linspace(-0.55, 0.55, [5, 4, 3][lod])):
        length = rnd.uniform(0.95, 1.30)
        width = rnd.uniform(0.13, 0.19)
        bpy.ops.mesh.primitive_plane_add(size=1, location=(x, -0.03, 1.90 - length / 2))
        st = bpy.context.active_object
        st.scale = (width, length, 1)
        st.rotation_euler = (pi / 2, 0, 0)
        bpy.ops.object.transform_apply(scale=True, rotation=True)
        # Frozen still drape: slight S-curve, no motion.
        for v in st.data.vertices:
            t = (1.90 - v.co.z) / length
            v.co.y += -0.05 * sin(t * pi) - 0.02 * t
            v.co.x += 0.015 * sin(t * 4 + i)
        # Torn, uneven hem.
        zmin = min(v.co.z for v in st.data.vertices)
        for v in st.data.vertices:
            if v.co.z < zmin + 0.02:
                v.co.z += rnd.uniform(0.0, 0.09)
                v.co.x += rnd.uniform(-0.012, 0.012)
        # Give the strip thickness so it reads from both sides.
        mod = st.modifiers.new("solid", "SOLIDIFY")
        mod.thickness = 0.004
        p.select_only(st)
        bpy.ops.object.modifier_apply(modifier=mod.name)
        st.data.materials.append(p.material("pale_cloth"))
        strips.append(st)
    cloth = join_all("cloth", strips, ["pale_cloth"])
    out = join_all("hanging", [frame, cloth], ["white_stone", "pale_cloth"])
    return out


MODELS = {
    "BonePileSmall": lambda: bone_pile(0.40, [5, 4, 3][lod], 1, 11),
    "BonePileMedium": lambda: bone_pile(0.75, [9, 7, 4][lod], 2, 23),
    "BonePileLarge": lambda: bone_pile(1.15, [14, 10, 6][lod], 3, 37),
    "OssuaryPanel": lambda: ossuary_panel(0),
    "OssuaryPanelB": lambda: ossuary_panel(1),
    "OssuaryPanelC": lambda: ossuary_panel(2),
    "PaleFlowers": pale_flowers,
    "SarcophagusClosed": lambda: sarcophagus(False),
    "SarcophagusOpen": lambda: sarcophagus(True),
    "ShrineStele": shrine_stele,
    "DustDrift": dust_drift,
    "ClothStrips": cloth_strips,
}

TRIS = {  # LOD0 budget per model; LOD1/2 are decimated from the built mesh
    "BonePileSmall": 0, "BonePileMedium": 0, "BonePileLarge": 0,
    # Panels and flowers budget per part inside their builders (decimating the
    # joined mesh would collapse the thin niche frames first).
    "OssuaryPanel": 0, "OssuaryPanelB": 0, "OssuaryPanelC": 0, "PaleFlowers": 0,
    "SarcophagusClosed": 2500,
    "SarcophagusOpen": 2600, "ShrineStele": 3500, "DustDrift": 1400,
    "ClothStrips": 2200,
}


def main():
    global lod
    args = p.args()
    proof = "preview" in args
    names = [a for a in args if a in MODELS] or list(MODELS)
    make_textures()
    for name in names:
        objs = []
        p.reset()
        make_textures()
        for lod_i in range(1 if proof else 3):
            lod = lod_i
            ob = MODELS[name]()
            if not proof and TRIS.get(name):
                target = [TRIS[name], int(TRIS[name] * 0.35), int(TRIS[name] * 0.12)][lod_i]
                if p.triangles(ob) > target:
                    p.decimate(ob, target)
            # Flower cards keep their painted 0..1 UV and the ossuary frames are
            # smart-projected inside the builder (the bones keep their own UVs);
            # every other model is smart-projected here.
            if name not in ("PaleFlowers", "OssuaryPanel", "OssuaryPanelB", "OssuaryPanelC"):
                try:
                    p.smart_uv(ob, 66, 0.004)
                except Exception as exc:
                    print("UV skip", name, exc)
            p.smooth(ob, 70)
            ob.name = f"{name}_LOD{lod_i}"
            objs.append(ob)
            print(name, lod_i, p.triangles(ob), tuple(round(x, 2) for x in p.dims(ob)))
        if proof:
            p.preview(objs, name, view=(0.9, -1.2, 0.65), samples=16)
        else:
            staging = os.path.join(p.ROOT, "Temp", "BladeMuryExport")
            p.export(objs, staging, name)
            dest = os.path.join(p.PROPS, FOLDER, name + ".fbx")
            os.makedirs(os.path.dirname(dest), exist_ok=True)
            os.replace(os.path.join(staging, name + ".fbx"), dest)
            print("WROTE", dest)


if __name__ == "__main__":
    main()
