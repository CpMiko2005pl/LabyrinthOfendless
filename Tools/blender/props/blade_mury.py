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
from math import sin, cos, pi

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import proplib as p  # noqa: E402

FOLDER = "BladeMury"
TEXDIR = os.path.join(p.PROPS, FOLDER, "textures")
_orig_tex_path = p.tex_path


def texture(set_name, kind):
    if set_name in ("white_stone", "chalk"):
        return os.path.join(TEXDIR, f"{set_name}_{kind}_1k.jpg")
    if set_name == "pale_cloth":
        return os.path.join(p.PROPS, "HunterQuarter", "textures", f"rough_linen_{kind}_1k.jpg")
    if set_name == "flower":
        return os.path.join(TEXDIR, f"flower_{kind}_1k.png")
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


def ossuary_panel():
    parts = [box("back", 0, 0.02, 1.15, 2.4, 0.20, 2.3, "white_stone")]
    # Recess frames: vertical and horizontal stone ribs leave 4x3 niches.
    for i in range(5):
        parts.append(box(f"v{i}", -1.14 + i * 0.57, -0.09, 1.15, 0.09, 0.06, 2.14, "white_stone"))
    for k in range(4):
        parts.append(box(f"h{k}", 0, -0.09, 0.16 + k * 0.66, 2.37, 0.06, 0.09, "white_stone"))
    ob = join_all("panel", parts, ["white_stone"])
    skulls = []
    rnd = random.Random(41 + lod)
    per = [1100, 500, 200][lod]
    for col in range(4):
        for row in range(3):
            sk = import_part("skull/skull.fbx", per)
            x = -0.855 + col * 0.57 + rnd.uniform(-0.02, 0.02)
            z = 0.36 + row * 0.66  # skull origin is at its base after to_ground
            place(sk, x, -0.02, z, rot_z=rnd.uniform(-0.15, 0.15),
                  rot_x=rnd.uniform(-0.1, 0.2), scale=1.55)
            skulls.append(sk)
    skull_ob = join_all("panelskulls", skulls, ["bone"])
    out = join_all("ossuary", [ob, skull_ob], ["white_stone", "bone"])
    # Material slots after join: keep both; smart UV would mix them, so pack per-material is skipped.
    return out


def pale_flowers():
    rnd = random.Random(7 + lod)
    mb = p.MB()
    n = [11, 8, 5][lod]
    heads = []
    for i in range(n):
        a = rnd.uniform(0, 2 * pi)
        r = 0.28 * rnd.random()
        x, y = r * cos(a), r * sin(a)
        h = rnd.uniform(0.28, 0.46)
        pts = [(x, y, 0), (x + rnd.uniform(-0.03, 0.03), y, h * 0.6), (x, y, h)]
        mb.sweep(pts, p.prof_round(5, 0.006), up=p.V(0, 0, 1), group="stem")
        heads.append((x, y, h))
    mb.pack()
    stems = mb.obj("stems", ["bone"])  # pale stems take the bone material in Unity (own slot below)
    stems.data.materials.clear()
    stems.data.materials.append(p.material("pale_cloth"))
    cards = []
    for (x, y, h) in heads:
        for k in range(2):
            bpy.ops.mesh.primitive_plane_add(size=1, location=(x, y, h + 0.08))
            card = bpy.context.active_object
            card.scale = (0.17, 0.30, 1.0)
            card.rotation_euler = (pi / 2, 0, k * pi / 2 + rnd.uniform(-0.3, 0.3))
            bpy.ops.object.transform_apply(scale=True, rotation=True)
            card.data.materials.append(flower_material())
            cards.append(card)
    out = join_all("flowers", [stems] + cards, ["pale_cloth", "flower"])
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


def dust_drift():
    bpy.ops.mesh.primitive_uv_sphere_add(segments=[24, 16, 10][lod], ring_count=[12, 8, 5][lod],
                                         location=(0, 0, 0.02))
    ob = bpy.context.active_object
    ob.name = "drift"
    ob.scale = (0.85, 0.55, 0.16)
    bpy.ops.object.transform_apply(scale=True)
    # Gentle uneven top.
    rnd = random.Random(3)
    for v in ob.data.vertices:
        if v.co.z > 0:
            v.co.z *= 1 + 0.25 * sin(v.co.x * 5 + rnd.random()) * cos(v.co.y * 6)
    ob.data.materials.append(p.material("chalk"))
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
    "OssuaryPanel": ossuary_panel,
    "PaleFlowers": pale_flowers,
    "SarcophagusClosed": lambda: sarcophagus(False),
    "SarcophagusOpen": lambda: sarcophagus(True),
    "ShrineStele": shrine_stele,
    "DustDrift": dust_drift,
    "ClothStrips": cloth_strips,
}

TRIS = {  # LOD0 budget per model; LOD1/2 are decimated from the built mesh
    "BonePileSmall": 0, "BonePileMedium": 0, "BonePileLarge": 0,
    "OssuaryPanel": 9000, "PaleFlowers": 0, "SarcophagusClosed": 2500,
    "SarcophagusOpen": 2600, "ShrineStele": 3500, "DustDrift": 900,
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
            # Flower cards keep their painted 0..1 UV; every other model is smart-projected.
            if name != "PaleFlowers":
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
