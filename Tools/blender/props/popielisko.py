"""Popielisko (the Ashen Waste, from 2.5 km): charred beams, ash drifts, an ember
strip, burnt cart and furniture, scorched stump and trunk, a cult brazier and a
burnt gate frame. Blender 5.1, run headless:

  blender -b -P Tools/blender/props/popielisko.py -- preview   contact renders only
  blender -b -P Tools/blender/props/popielisko.py              FBX files + previews
  blender -b -P Tools/blender/props/popielisko.py -- BeamLean  one model

Each model is one FBX in Models/Props/Popielisko with _LOD0/_LOD1/_LOD2 inside,
pivot on the ground, metres, Z up in Blender (Unity Y up after export).
Surfaces (CC0 scans, 1K, in Popielisko/textures): charred wood from Poly Haven
dark_wooden_planks darkened by the Unity material, ash from burned_ground_01,
soot iron from rusty_metal_02. The ember strip and the brazier bed use the baked
ember_cracks_1k.png as emission (glows, casts no light).
"""
import os
import sys
import math
import random

import bpy
from mathutils import Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import proplib as p

FOLDER = "Popielisko"
TEX = os.path.join(p.PROPS, FOLDER, "textures")
HQ_TEX = os.path.join(p.PROPS, "HunterQuarter", "textures")


def _img(path, non_color=False):
    im = bpy.data.images.load(path, check_existing=True)
    if non_color:
        im.colorspace_settings.name = "Non-Color"
    return im


def make_mat(name, diff, nor=None, arm=None, dark=1.0, emission=None, rough=0.9):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next((n for n in nt.nodes if n.bl_idname == "ShaderNodeBsdfPrincipled"), None)
    if bsdf is None:
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        out = next((n for n in nt.nodes if n.bl_idname == "ShaderNodeOutputMaterial"), None)
        if out:
            nt.links.new(bsdf.outputs[0], out.inputs[0])
    bsdf.inputs["Roughness"].default_value = rough
    if diff:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = _img(diff)
        if dark != 1.0:
            hsv = nt.nodes.new("ShaderNodeMixRGB")
            hsv.blend_type = "MULTIPLY"
            hsv.inputs[0].default_value = 1.0
            hsv.inputs[2].default_value = (dark, dark, dark, 1)
            nt.links.new(t.outputs["Color"], hsv.inputs[1])
            nt.links.new(hsv.outputs["Color"], bsdf.inputs["Base Color"])
        else:
            nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    if nor:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = _img(nor, True)
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(t.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if emission:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = _img(emission)
        bsdf.inputs["Emission Strength"].default_value = 2.2
        nt.links.new(t.outputs["Color"], bsdf.inputs["Emission Color"])
    return m


def mats():
    return {
        "charred_wood": make_mat("charred_wood",
                                 os.path.join(TEX, "dark_wooden_planks_diff_1k.jpg"),
                                 os.path.join(TEX, "dark_wooden_planks_nor_gl_1k.jpg"), dark=0.42),
        "ash": make_mat("ash",
                        os.path.join(TEX, "burned_ground_01_diff_1k.jpg"),
                        os.path.join(TEX, "burned_ground_01_nor_gl_1k.jpg"), rough=0.96),
        "soot_iron": make_mat("soot_iron",
                              os.path.join(HQ_TEX, "rusty_metal_02_diff_1k.jpg"),
                              os.path.join(HQ_TEX, "rusty_metal_02_nor_gl_1k.jpg"), dark=0.13, rough=0.62),
        "ember": make_mat("ember",
                          os.path.join(TEX, "dark_wooden_planks_diff_1k.jpg"),
                          os.path.join(TEX, "dark_wooden_planks_nor_gl_1k.jpg"), dark=0.10,
                          emission=os.path.join(TEX, "ember_cracks_1k.png"), rough=0.95),
    }


M = {}


def box(name, loc, dim, rot=(0, 0, 0), mat=None, bevel=0.012):
    bpy.ops.mesh.primitive_cube_add(location=loc, rotation=rot)
    ob = bpy.context.active_object
    ob.name = name
    ob.dimensions = dim
    p.select_only(ob)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if bevel:
        mod = ob.modifiers.new("bev", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        bpy.ops.object.modifier_apply(modifier=mod.name)
    if mat:
        ob.data.materials.append(mat)
    return ob


def cyl(name, loc, radius, depth, rot=(0, 0, 0), mat=None, verts=14, r2=None):
    bpy.ops.mesh.primitive_cone_add(location=loc, rotation=rot, vertices=verts,
                                    radius1=radius, radius2=radius if r2 is None else r2, depth=depth)
    ob = bpy.context.active_object
    ob.name = name
    p.select_only(ob)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if mat:
        ob.data.materials.append(mat)
    return ob


def join(objs, name):
    p.select_only(objs)
    bpy.ops.object.join()
    ob = bpy.context.active_object
    ob.name = name
    return ob


def finish(objs, name, target):
    ob = join(objs, name + "_LOD0") if len(objs) > 1 else objs[0]
    ob.name = name + "_LOD0"
    p.smart_uv(ob, angle=58, margin=0.004)
    p.smooth(ob, 55)
    p.to_ground(ob)
    out = [ob]
    for lod, share in ((1, 0.35), (2, 0.12)):
        low = ob.copy()
        low.data = ob.data.copy()
        low.name = f"{name}_LOD{lod}"
        low.data.name = low.name
        bpy.context.scene.collection.objects.link(low)
        p.decimate(low, max(120, int(target * share)))
        out.append(low)
    for o in out:
        print(name, o.name, p.triangles(o), tuple(round(x, 2) for x in p.dims(o)))
    return out


# ---------------------------------------------------------------- models

def beam_lean():
    # Three rafters leaning on a wall behind (+Y): feet on the ground, tops at 2.7 m.
    o = []
    for i, (x, lean, yaw) in enumerate(((-0.85, -0.44, 0.06), (0.0, -0.40, -0.04), (0.85, -0.46, 0.10))):
        o.append(box(f"beam{i}", (x, 0.62, 1.36), (0.20, 0.26, 3.0), (lean, 0, yaw), M["charred_wood"]))
    o.append(box("rafter", (-0.2, 1.05, 2.30), (1.9, 0.14, 0.18), (-0.30, 0, 0.06), M["charred_wood"]))
    o.append(box("broken", (1.30, -0.15, 0.55), (0.16, 0.20, 1.25), (0.9, 0.2, 0.4), M["charred_wood"]))
    o.append(box("foot", (-1.3, -0.55, 0.16), (1.4, 0.18, 0.32), (0, 0, 0.5), M["charred_wood"]))
    return finish(o, "BeamLean", 2600)


def beam_fallen():
    o = [box("main", (0, 0, 0.22), (3.4, 0.26, 0.34), (0, 0.06, 0.10), M["charred_wood"]),
         box("cross", (0.3, 0.1, 0.42), (2.6, 0.20, 0.26), (0, -0.05, -0.55), M["charred_wood"]),
         box("short", (-1.1, -0.5, 0.14), (1.5, 0.18, 0.22), (0, 0, 0.9), M["charred_wood"]),
         box("stub", (1.45, 0.55, 0.30), (0.7, 0.22, 0.5), (0.3, 0, 0.2), M["charred_wood"])]
    return finish(o, "BeamFallen", 2200)


def ash_drift(name, sx, sy, h, seed):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=28, ring_count=14, location=(0, 0, 0))
    ob = bpy.context.active_object
    rnd = random.Random(seed)
    for v in ob.data.vertices:
        n = noise.noise(Vector((v.co.x * 1.7 + seed, v.co.y * 1.7, v.co.z)))
        v.co.x *= sx * (1 + 0.10 * n)
        v.co.y *= sy * (1 + 0.10 * n)
        v.co.z = max(0.0, v.co.z * h + 0.05 * n * h)
    ob.data.materials.append(M["ash"])
    return finish([ob], name, 1500)


def ember_strip():
    o = [box("bed", (0, 0, 0.035), (2.3, 0.34, 0.07), (0, 0, 0.04), M["ember"], 0.02),
         box("lip1", (-0.4, 0.20, 0.05), (1.2, 0.07, 0.10), (0, 0, 0.10), M["charred_wood"]),
         box("lip2", (0.5, -0.20, 0.05), (1.1, 0.07, 0.10), (0, 0, -0.06), M["charred_wood"])]
    return finish(o, "EmberStrip", 700)


def burnt_cart():
    o = []
    for s in (-1, 1):
        bpy.ops.mesh.primitive_torus_add(location=(0, s * 0.62, 0.52), rotation=(math.pi / 2, 0, 0),
                                         major_radius=0.44, minor_radius=0.055,
                                         major_segments=20, minor_segments=8)
        w = bpy.context.active_object
        w.name = f"wheel{s}"
        w.data.materials.append(M["charred_wood"])
        o.append(w)
        o.append(cyl(f"hub{s}", (0, s * 0.66, 0.52), 0.11, 0.10, (math.pi / 2, 0, 0), M["soot_iron"], 12))
        for k in range(6):
            a = k * math.pi / 3
            o.append(box(f"sp{s}_{k}", (0.24 * math.cos(a), s * 0.62, 0.52 + 0.24 * math.sin(a)),
                         (0.05, 0.05, 0.46), (a, 0, 0), M["charred_wood"], 0.005))
    o.append(box("bed", (0, 0, 0.78), (1.9, 1.15, 0.09), (0, 0.03, 0), M["charred_wood"]))
    o.append(box("side", (0, 0.58, 0.98), (1.9, 0.07, 0.34), (0.12, 0, 0), M["charred_wood"]))
    o.append(box("side2", (-0.3, -0.60, 0.90), (1.3, 0.07, 0.28), (-0.3, 0, 0.15), M["charred_wood"]))
    o.append(box("shaft1", (1.55, 0.35, 0.45), (1.4, 0.09, 0.09), (0, 0.35, -0.25), M["charred_wood"]))
    o.append(box("shaft2", (1.45, -0.40, 0.30), (1.2, 0.09, 0.09), (0, 0.55, 0.3), M["charred_wood"]))
    o.append(box("ashbed", (0, 0, 0.86), (1.6, 0.9, 0.06), (0, 0, 0), M["ash"], 0.03))
    return finish(o, "BurntCart", 5200)


def burnt_furniture():
    o = [box("top", (0, 0, 0.74), (1.35, 0.85, 0.07), (0.04, 0.05, 0.08), M["charred_wood"]),
         box("top2", (0.25, 0.1, 0.70), (0.7, 0.6, 0.06), (-0.10, -0.14, 0.3), M["charred_wood"])]
    for x, y, h, rx in ((-0.58, -0.34, 0.72, 0), (0.58, -0.34, 0.70, 0.06), (-0.58, 0.34, 0.72, 0), (0.58, 0.34, 0.34, 0.5)):
        o.append(box(f"leg{x}{y}", (x, y, h / 2), (0.09, 0.09, h), (rx, 0, 0), M["charred_wood"]))
    o.append(box("stool", (1.05, -0.55, 0.16), (0.42, 0.42, 0.06), (0.2, 1.35, 0.4), M["charred_wood"]))
    o.append(box("drawer", (-0.9, 0.55, 0.10), (0.55, 0.38, 0.20), (0.1, 0, 0.7), M["charred_wood"]))
    return finish(o, "BurntFurniture", 3600)


def scorched_stump():
    o = [cyl("stump", (0, 0, 0.42), 0.42, 0.85, (0, 0, 0), M["charred_wood"], 16, 0.30)]
    for k in range(5):
        a = k * 2 * math.pi / 5 + 0.3
        o.append(cyl(f"root{k}", (0.45 * math.cos(a), 0.45 * math.sin(a), 0.10), 0.09, 0.8,
                     (math.pi / 2.3, 0, -a), M["charred_wood"], 8, 0.03))
    o.append(cyl("spike", (0.08, 0.05, 0.95), 0.07, 0.45, (0.18, 0.1, 0), M["charred_wood"], 8, 0.01))
    return finish(o, "ScorchedStump", 2800)


def fallen_trunk():
    o = [cyl("trunk", (0, 0, 0.34), 0.30, 3.6, (0, math.pi / 2, 0.08), M["charred_wood"], 16, 0.20)]
    for x, a in ((-1.0, 0.5), (0.2, -0.4), (1.1, 0.7)):
        o.append(cyl(f"branch{x}", (x, 0.15, 0.55), 0.07, 0.75, (a, 0.3, 0), M["charred_wood"], 8, 0.02))
    o.append(box("ashpile", (0.6, -0.45, 0.06), (1.5, 0.6, 0.12), (0, 0, 0.2), M["ash"], 0.05))
    return finish(o, "FallenTrunkScorched", 4200)


def cult_brazier():
    o = [cyl("bowl", (0, 0, 0.78), 0.46, 0.30, (0, 0, 0), M["soot_iron"], 20, 0.30),
         cyl("rim", (0, 0, 0.94), 0.47, 0.05, (0, 0, 0), M["soot_iron"], 20),
         cyl("bed", (0, 0, 0.90), 0.38, 0.05, (0, 0, 0), M["ember"], 18),
         cyl("stem", (0, 0, 0.45), 0.07, 0.45, (0, 0, 0), M["soot_iron"], 10)]
    for k in range(3):
        a = k * 2 * math.pi / 3
        o.append(box(f"leg{k}", (0.30 * math.cos(a), 0.30 * math.sin(a), 0.28),
                     (0.06, 0.06, 0.62), (0.35 * math.sin(a), -0.35 * math.cos(a), 0), M["soot_iron"], 0.008))
    for k in range(4):
        a = k * math.pi / 2 + 0.4
        o.append(cyl(f"chain{k}", (0.50 * math.cos(a), 0.50 * math.sin(a), 0.84), 0.028, 0.12,
                     (0, 0, 0), M["soot_iron"], 8))
    return finish(o, "CultBrazier", 4600)


def gate_frame():
    o = [box("post1", (-0.95, 0, 1.25), (0.24, 0.30, 2.5), (0, 0, 0.03), M["charred_wood"]),
         box("post2", (0.95, 0, 1.18), (0.24, 0.30, 2.36), (0.05, 0, -0.04), M["charred_wood"]),
         box("lintel", (0, 0, 2.48), (2.25, 0.32, 0.26), (0, 0, 0.02), M["charred_wood"]),
         box("door", (-0.45, 0.06, 1.05), (0.85, 0.07, 2.0), (0, 0, 0.16), M["charred_wood"]),
         box("band1", (-0.95, -0.17, 1.9), (0.30, 0.03, 0.14), (0, 0, 0), M["soot_iron"], 0.004),
         box("band2", (0.95, -0.17, 0.7), (0.30, 0.03, 0.14), (0, 0, 0), M["soot_iron"], 0.004),
         box("fallen", (1.6, -0.7, 0.12), (1.6, 0.24, 0.24), (0, 0, 0.8), M["charred_wood"])]
    return finish(o, "GateFrameBurnt", 3400)


# ---------------------------------------------------------------- extra maps

def bake_maps():
    """Ember crack glow, falling-ash flakes (2x2) and a soot wall decal, baked in Blender."""
    def new_img(name, w, h, path):
        im = bpy.data.images.new(name, w, h, alpha=True)
        px = [0.0] * (w * h * 4)
        return im, px, w, h, path

    # ember: dark bed, orange ridged cracks
    im, px, w, h, _ = new_img("ember", 1024, 1024, os.path.join(TEX, "ember_cracks_1k.png"))
    for y in range(h):
        for x in range(w):
            n = noise.noise(Vector((x * 0.012, y * 0.012, 3.7)))
            n2 = noise.noise(Vector((x * 0.045, y * 0.045, 9.1)))
            glow = max(0.0, 1.0 - abs(n * 2.6 + n2 * 0.7)) ** 6
            hot = max(0.0, glow - 0.55) * 2.2
            i = (y * w + x) * 4
            px[i] = min(1.0, glow * 0.95 + hot * 0.9)
            px[i + 1] = glow * 0.32 + hot * 0.55
            px[i + 2] = hot * 0.16
            px[i + 3] = 1.0
    im.pixels = px
    im.filepath_raw = os.path.join(TEX, "ember_cracks_1k.png")
    im.file_format = "PNG"
    im.save()

    # falling ash: 2x2 soft flake clusters, alpha
    im, px, w, h, _ = new_img("ashfall", 512, 512, os.path.join(p.PROPS, FOLDER, "textures", "falling_ash_2x2.png"))
    rnd = random.Random(7)
    flakes = [(rnd.uniform(0, 512), rnd.uniform(0, 512), rnd.uniform(3, 13)) for _ in range(260)]
    for y in range(h):
        for x in range(w):
            a = 0.0
            for fx, fy, r in flakes:
                d = math.hypot((x - fx + 256) % 512 - 256, (y - fy + 256) % 512 - 256)
                a = max(a, max(0.0, 1.0 - d / r))
            i = (y * w + x) * 4
            px[i] = px[i + 1] = px[i + 2] = 0.82
            px[i + 3] = a * 0.9
    im.pixels = px
    im.filepath_raw = os.path.join(TEX, "falling_ash_2x2.png")
    im.file_format = "PNG"
    im.save()

    # soot decal: irregular dark stain, alpha fades out
    im, px, w, h, _ = new_img("soot", 512, 512, os.path.join(TEX, "soot_decal_1k.png"))
    for y in range(h):
        for x in range(w):
            dx, dy = (x - 256) / 230.0, (y - 300) / 230.0
            d = math.hypot(dx, dy * 1.25)
            n = noise.noise(Vector((x * 0.02, y * 0.02, 5.5))) * 0.35
            streak = max(0.0, 1.0 - abs(dx + n * 0.4)) * max(0.0, -dy) * 0.7
            a = max(0.0, 1.0 - d + n) * 0.88 + streak * max(0.0, 1.0 - d)
            i = (y * w + x) * 4
            px[i] = px[i + 1] = px[i + 2] = 0.03
            px[i + 3] = min(1.0, a)
    im.pixels = px
    im.filepath_raw = os.path.join(TEX, "soot_decal_1k.png")
    im.file_format = "PNG"
    im.save()
    print("BAKED ember, falling ash, soot")


MODELS = {
    "BeamLean": beam_lean, "BeamFallen": beam_fallen,
    "AshDriftSmall": lambda: ash_drift("AshDriftSmall", 0.62, 0.50, 0.20, 11),
    "AshDriftMedium": lambda: ash_drift("AshDriftMedium", 1.10, 0.85, 0.34, 22),
    "AshDriftLarge": lambda: ash_drift("AshDriftLarge", 1.70, 1.30, 0.52, 33),
    "EmberStrip": ember_strip, "BurntCart": burnt_cart, "BurntFurniture": burnt_furniture,
    "ScorchedStump": scorched_stump, "FallenTrunkScorched": fallen_trunk,
    "CultBrazier": cult_brazier, "GateFrameBurnt": gate_frame,
}

if __name__ == "__main__":
    args = p.args()
    proof = "preview" in args
    wanted = [a for a in args if a in MODELS]
    bake_maps()
    M.update(mats())
    for name, build in MODELS.items():
        if wanted and name not in wanted:
            continue
        p.reset()
        M.clear()
        M.update(mats())
        objs = build()
        if proof:
            p.preview(objs[:1], name, view=(0.9, -1.2, 0.65), lens=50, samples=16)
        else:
            staging = os.path.join(p.ROOT, "Temp", "PopieliskoExport")
            p.export(objs, staging, name)
            os.makedirs(os.path.join(p.PROPS, FOLDER), exist_ok=True)
            os.replace(os.path.join(staging, name + ".fbx"),
                       os.path.join(p.PROPS, FOLDER, name + ".fbx"))
            p.preview(objs[:1], name, view=(0.9, -1.2, 0.65), lens=50, samples=16)
