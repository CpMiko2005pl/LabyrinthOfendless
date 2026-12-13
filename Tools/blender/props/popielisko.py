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


def _plate(name, loc, sx, sy, h, seed, mat, yaw=0.0, tilt=0.0):
    # A thin, noise-broken crust plate (flattened displaced sphere).
    bpy.ops.mesh.primitive_uv_sphere_add(segments=18, ring_count=9, location=loc)
    ob = bpy.context.active_object
    ob.name = name
    rnd = random.Random(seed)
    for v in ob.data.vertices:
        n = noise.noise(Vector((v.co.x * 2.3 + seed, v.co.y * 2.3, v.co.z * 1.4)))
        v.co.x *= sx * (1 + 0.22 * n)
        v.co.y *= sy * (1 + 0.22 * n)
        v.co.z = v.co.z * h + 0.35 * n * h
    ob.rotation_euler = (tilt, tilt * 0.6, yaw)
    p.select_only(ob)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    ob.data.materials.append(mat)
    return ob


def _chunk(name, loc, s, seed, mat):
    # A charred crumb: a small displaced icosphere, never a clean box.
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1.0, location=loc)
    ob = bpy.context.active_object
    ob.name = name
    rnd = random.Random(seed)
    for v in ob.data.vertices:
        n = noise.noise(Vector((v.co.x * 1.8 + seed, v.co.y * 1.8, v.co.z)))
        k = s * (0.75 + 0.35 * abs(n))
        v.co.x *= k * rnd.uniform(0.8, 1.25)
        v.co.y *= k * rnd.uniform(0.7, 1.1)
        v.co.z *= k * 0.62
    ob.rotation_euler = (rnd.uniform(0, 3), rnd.uniform(0, 3), rnd.uniform(0, 3))
    p.select_only(ob)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    ob.data.materials.append(mat)
    return ob


def _ember_bed(name, size_x, size_y, mound, seed, crack):
    """A low ash bed with sunken crack channels. Faces deep in a channel take the
    ember material, the rest ash with charred patches, so the glow only shows
    down in the cracks under the crust. `crack(x, y)` returns the distance in
    metres to the nearest crack line."""
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=34, y_subdivisions=20, size=1.0, location=(0, 0, 0))
    ob = bpy.context.active_object
    ob.name = name
    rnd = random.Random(seed)
    width = 0.062
    depth = mound * 0.82
    for v in ob.data.vertices:
        # Jagged outline: push the rim in and out with noise, never a rectangle.
        gu, gv = v.co.x * 2, v.co.y * 2
        r = math.hypot(gu, gv)
        rim = 1.0 + 0.16 * noise.noise(Vector((v.co.x * 3.1 + seed, v.co.y * 3.1, 0.7))) * r * r
        x = v.co.x * size_x * rim + rnd.uniform(-0.008, 0.008)
        y = v.co.y * size_y * rim + rnd.uniform(-0.008, 0.008)
        dome = max(0.0, 1.0 - gu * gu) * max(0.0, 1.0 - gv * gv)
        n = noise.noise(Vector((x * 2.6 + seed, y * 2.6, 1.3)))
        fine = noise.noise(Vector((x * 9.0 + seed, y * 9.0, 4.1)))
        # Feather the rim right down to the ground so the bed never ends in a slab edge.
        edge = min(1.0, max(0.0, (1.12 - r) / 0.22))
        z = mound * dome ** 0.65 * (0.82 + 0.30 * n) * edge + 0.012 * fine * edge
        d = crack(x, y)
        z -= depth * math.exp(-(d / width) ** 2) * min(1.0, dome * 3.0) * edge
        v.co.x, v.co.y, v.co.z = x, y, max(0.004, z)
    ob.data.materials.append(M["ash"])
    ob.data.materials.append(M["ember"])
    ob.data.materials.append(M["charred_wood"])
    for poly in ob.data.polygons:
        cx, cy, cz = poly.center
        if crack(cx, cy) < width * 1.15 and cz < mound * 0.68:
            poly.material_index = 1
        elif noise.noise(Vector((cx * 3.4 + seed, cy * 3.4, 8.2))) > 0.34:
            poly.material_index = 2
        else:
            poly.material_index = 0
    p.select_only(ob)
    sol = ob.modifiers.new("sol", "SOLIDIFY")
    sol.thickness = 0.035
    sol.offset = -1.0
    bpy.ops.object.modifier_apply(modifier=sol.name)
    return ob


def _dist_to_segments(x, y, segs):
    best = 1e9
    for (ax, ay), (bx, by) in segs:
        dx, dy = bx - ax, by - ay
        t = max(0.0, min(1.0, ((x - ax) * dx + (y - ay) * dy) / max(1e-9, dx * dx + dy * dy)))
        best = min(best, math.hypot(x - (ax + t * dx), y - (ay + t * dy)))
    return best


def ember_strip():
    # A long wandering fissure at a wall foot: ash bed, one sunken crack line,
    # crust plates along both rims half-covering the glow, charred crumbs.
    seed = 41
    rnd = random.Random(seed)
    path = [(-1.15 + 0.23 * i, 0.13 * math.sin(i * 1.35 + seed) + rnd.uniform(-0.03, 0.03)) for i in range(11)]
    segs = list(zip(path, path[1:]))
    o = [_ember_bed("bed", 2.3, 0.62, 0.085, seed, lambda x, y: _dist_to_segments(x, y, segs))]
    for i in range(7):
        px = -0.95 + 0.30 * i + rnd.uniform(-0.05, 0.05)
        py = 0.13 * math.sin((i + 0.5) * 1.35 + seed) + (0.17 if i % 2 else -0.18) + rnd.uniform(-0.03, 0.03)
        o.append(_plate(f"crust{i}", (px, py, 0.055), rnd.uniform(0.13, 0.22), rnd.uniform(0.08, 0.13),
                        0.035, seed + i, M["ash"], yaw=rnd.uniform(0, 3), tilt=rnd.uniform(-0.10, 0.10)))
    for i in range(7):
        o.append(_chunk(f"crumb{i}", (rnd.uniform(-1.15, 1.15), rnd.uniform(-0.30, 0.30), 0.03),
                        rnd.uniform(0.035, 0.075), seed + 30 + i, M["charred_wood"]))
    return finish(o, "EmberStrip", 2800)


def ember_pile():
    # A smouldering mound: domed ash pile, three crack branches running out
    # from a hot centre, crust plates on the dome, crumbs spilt at the skirt.
    seed = 73
    rnd = random.Random(seed)
    segs = []
    for a in (0.4, 2.5, 4.4):
        pts = [(0.0, 0.0)]
        for k in (1, 2, 3):
            r = 0.16 * k
            wob = a + rnd.uniform(-0.35, 0.35)
            pts.append((r * math.cos(wob), r * math.sin(wob)))
        segs += list(zip(pts, pts[1:]))
    o = [_ember_bed("pile", 1.18, 1.10, 0.24, seed, lambda x, y: _dist_to_segments(x, y, segs))]
    for i in range(6):
        a = i * 1.05 + 0.3
        r = rnd.uniform(0.16, 0.36)
        o.append(_plate(f"crust{i}", (r * math.cos(a), r * math.sin(a), 0.24 * (1 - (r / 0.55) ** 2) + 0.02),
                        rnd.uniform(0.11, 0.18), rnd.uniform(0.08, 0.13), 0.04, seed + i, M["ash"],
                        yaw=rnd.uniform(0, 3), tilt=rnd.uniform(-0.28, 0.28)))
    for i in range(10):
        a = rnd.uniform(0, 6.28)
        r = rnd.uniform(0.42, 0.62)
        o.append(_chunk(f"crumb{i}", (r * math.cos(a), r * math.sin(a), 0.025),
                        rnd.uniform(0.03, 0.08), seed + 40 + i, M["charred_wood"]))
    return finish(o, "EmberPile", 3200)


def ember_fissure():
    # A cracked hearth patch: two crossing fissures in a low bed, bigger tilted
    # crust plates bridging the gaps so the glow is mostly hidden from above.
    seed = 97
    rnd = random.Random(seed)
    p1 = [(-0.85 + 0.21 * i, -0.28 + 0.07 * i + rnd.uniform(-0.03, 0.03)) for i in range(9)]
    p2 = [(-0.55 + 0.14 * i, 0.42 - 0.10 * i + rnd.uniform(-0.03, 0.03)) for i in range(9)]
    segs = list(zip(p1, p1[1:])) + list(zip(p2, p2[1:]))
    o = [_ember_bed("bed", 1.7, 1.05, 0.075, seed, lambda x, y: _dist_to_segments(x, y, segs))]
    for i, (px, py) in enumerate(((-0.55, -0.08), (-0.1, 0.12), (0.38, -0.16), (0.05, -0.30), (-0.35, 0.30), (0.55, 0.18))):
        o.append(_plate(f"slab{i}", (px + rnd.uniform(-0.05, 0.05), py + rnd.uniform(-0.04, 0.04), 0.055),
                        rnd.uniform(0.18, 0.28), rnd.uniform(0.12, 0.19), 0.045, seed + i,
                        M["ash"] if i % 2 else M["charred_wood"], yaw=rnd.uniform(0, 3), tilt=rnd.uniform(-0.16, 0.16)))
    for i in range(6):
        o.append(_chunk(f"crumb{i}", (rnd.uniform(-0.8, 0.8), rnd.uniform(-0.45, 0.45), 0.03),
                        rnd.uniform(0.035, 0.07), seed + 50 + i, M["charred_wood"]))
    return finish(o, "EmberFissure", 3000)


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
            glow = max(0.0, 1.0 - abs(n * 3.0 + n2 * 0.8)) ** 8
            hot = max(0.0, glow - 0.60) * 2.4
            i = (y * w + x) * 4
            # A dim red floor everywhere, so an ember face is never a black hole;
            # only the crack lines on top of it really glow.
            px[i] = min(1.0, 0.09 + glow * 0.90 + hot * 0.9)
            px[i + 1] = 0.015 + glow * 0.30 + hot * 0.55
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
    "EmberStrip": ember_strip, "EmberPile": ember_pile, "EmberFissure": ember_fissure,
    "BurntCart": burnt_cart, "BurntFurniture": burnt_furniture,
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
