"""Blender 5.1, from project root: blender -b -P Tools/blender/props/courtyard.py -- statue|well
Inputs in AgentScripts/gpt3H: Poly Haven gothic_statue_1k.gltf with bin and textures,
rock_pitted_mossy and mossy_rock 1K JPGs in textures, and Well_ring.ply from well_ring.py.
Only finished FBX and 1K maps go into Assets. One mesh and material per prop.
"""
import math
from pathlib import Path
import shutil
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[3]
SRC = ROOT / "AgentScripts/gpt3H"
OUT = ROOT / "Assets/_Project/Models/Props/Generated"
MAPS = ("diff", "nor_gl", "arm")
STONE = "rock_pitted_mossy"
bpy.ops.wm.read_factory_settings(use_empty=True)


def center(obj, height, bottom=0):
    verts = obj.data.vertices
    lo = Vector(min(v.co[i] for v in verts) for i in range(3))
    hi = Vector(max(v.co[i] for v in verts) for i in range(3))
    offset = (hi + lo) / 2
    offset.z = lo.z
    for v in verts:
        v.co = (v.co - offset) * (height / (hi.z - lo.z))
        v.co.z += bottom
    obj.location = (0, 0, 0)


def reduce_mesh(obj, target):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=0.00001)
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    bm.to_mesh(obj.data)
    bm.free()
    mod = obj.modifiers.new("Budget", 'DECIMATE')
    mod.ratio = min(1.0, target / len(obj.data.polygons))
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)


def export(obj, name):
    obj.name = obj.data.name = name
    obj.data.materials.clear()
    obj.data.materials.append(bpy.data.materials.new(name))
    obj.data.update()
    obj.data.calc_loop_triangles()
    tris = len(obj.data.loop_triangles)
    print(name, "triangles", tris, "size", obj.dimensions, "floor", min(v.co.z for v in obj.data.vertices))
    assert tris <= 20000 and obj.data.uv_layers.active
    assert all(math.isfinite(x) for uv in obj.data.uv_layers.active.data for x in uv.uv)
    bpy.ops.export_scene.fbx(filepath=str(OUT / name / (name + "_1k.fbx")),
                            object_types={'MESH'}, bake_space_transform=True, use_triangles=True,
                            axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                            apply_scale_options='FBX_SCALE_ALL', bake_anim=False, path_mode='RELATIVE')


def plinth():
    # Recessed neck, worn coping and a double-stepped foot. Unroll each side independently.
    profile = [(1.26, 0), (1.26, .08), (1.22, .12), (1.15, .12), (1.15, .18),
               (1.10, .22), (1.10, .39), (1.16, .43), (1.20, .43), (1.20, .50), (1.17, .53)]
    n = 12
    verts, faces, coords = [], [], []
    for j, (radius, z) in enumerate(profile):
        for i in range(n):
            angle = (i + .5) * math.tau / n
            verts.append((math.cos(angle)*radius, math.sin(angle)*radius, z))
    length = [0]
    for a, b in zip(profile, profile[1:]):
        length.append(length[-1] + math.dist(a, b))
    for j in range(len(profile)-1):
        for i in range(n):
            a, b = j*n+i, j*n+(i+1)%n
            faces.append((a, b, b+n, a+n))
            u = .015 + (i*0.267) % .78
            v, w = [.008 + .162 * length[k]/length[-1] for k in (j, j+1)]
            coords.append([(u, v), (u+.136, v), (u+.136, w), (u, w)])
    for indices in (list(reversed(range(n))), list(range(len(verts)-n, len(verts)))):
        faces.append(indices)
        coords.append([(.5+.063*verts[k][0], .089+.063*verts[k][1]) for k in indices])
    data = bpy.data.meshes.new("Plinth")
    data.from_pydata(verts, [], faces)
    layer = data.uv_layers.new(name="UVMap")
    for face, uvs in zip(data.polygons, coords):
        for idx, uv in zip(face.loop_indices, uvs):
            layer.data[idx].uv = uv
    obj = bpy.data.objects.new("Plinth", data)
    bpy.context.collection.objects.link(obj)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    mod = obj.modifiers.new("Edge wear", 'BEVEL')
    mod.width, mod.segments = .009, 2
    bpy.ops.object.modifier_apply(modifier=mod.name)


def pack_map(dest, channel):
    # One atlas, same UV transform for all three maps. Copy scan data in raw colour space.
    def scan(name, rows):
        image = bpy.data.images.load(str(SRC / "textures" / f"{name}_{channel}_1k.jpg"))
        image.colorspace_settings.name = 'Non-Color'
        image.scale(1024, rows)
        return np.array(image.pixels[:], dtype=np.float32).reshape(rows, 1024, 4)
    pixels = np.concatenate([scan(STONE, 1024)[400:584], scan("gothic_statue", 840)])
    atlas = bpy.data.images.new(channel, 1024, 1024, alpha=False, is_data=True)
    atlas.pixels.foreach_set(pixels.ravel())
    atlas.filepath_raw = str(dest / f"veiled_statue_{channel}_1k.png")
    atlas.file_format = 'PNG'
    atlas.save()


def statue():
    dest = OUT / "veiled_statue/textures"
    dest.mkdir(exist_ok=True, parents=True)
    bpy.ops.import_scene.gltf(filepath=str(SRC / "gothic_statue_1k.gltf"))
    obj = bpy.context.object
    reduce_mesh(obj, 18300)
    center(obj, 2.53, .47)
    obj.data.uv_layers.active.name = "UVMap"
    for loop in obj.data.uv_layers.active.data:
        loop.uv.y = (184 + loop.uv.y * 840) / 1024
    plinth()
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.join()
    export(obj, "veiled_statue")
    for channel in MAPS:
        pack_map(dest, channel)


def well():
    dest = OUT / "stone_well/textures"
    dest.mkdir(exist_ok=True, parents=True)
    bpy.ops.wm.ply_import(filepath=str(SRC / "Well_ring.ply"))
    obj = bpy.context.object
    mesh = obj.data
    # The ring has one column per angle; unwrap by profile length before
    # reduction to keep the stone grain continuous over the coping.
    rows = 232
    assert len(mesh.vertices) == 560 * rows
    uv = mesh.uv_layers.new(name="UVMap")
    for face in mesh.polygons:
        face.use_smooth = True
        cols = [i // rows for i in face.vertices]
        levels = [i % rows for i in face.vertices]
        for loop, col, row in zip(face.loop_indices, cols, levels):
            if col == 0 and max(cols) == 559:
                col = 560
            if row == 0 and max(levels) == rows - 1:
                row = rows
            u = col / 560 * 3
            # Tile the 1K scan three times, with the UV seam along the underside.
            v = row / (rows - 1) if row < rows else 1.17
            uv.data[loop].uv = (u, v)
    reduce_mesh(obj, 19700)
    center(obj, .8)
    bpy.context.view_layer.update()
    w = max(obj.dimensions.x, obj.dimensions.y)
    for vertex in mesh.vertices:
        vertex.co.x *= 1.6 / w
        vertex.co.y *= 1.6 / w
    bm = bmesh.new()
    bm.from_mesh(mesh)
    assert all(e.is_manifold for e in bm.edges)
    bm.free()
    bpy.context.view_layer.update()
    # Reproject the round shoulder in cross-section. Row numbers alone stretch
    # the material where the surface turns from vertical wall to coping.
    for loop in mesh.loops:
        p = mesh.vertices[loop.vertex_index].co
        uv = mesh.uv_layers.active.data[loop.index].uv
        if uv.y > 1.05:
            uv.y = 1.22
            continue
        angle = math.atan2(max(0, p.z - .64), math.hypot(p.x, p.y) - .635)
        distance = .64 + .155 * angle
        if p.z < .64:
            distance = p.z if uv.y < .5 else 1.28 + .155 * math.pi - p.z
        uv.y = .65 * distance
        uv.x *= 4 / 3
    for polygon in mesh.polygons:
        polygon.use_smooth = True
    export(obj, "stone_well")
    for channel in MAPS:
        shutil.copyfile(SRC / "textures" / f"mossy_rock_{channel}_1k.jpg",
                        dest / f"stone_well_{channel}_1k.jpg")


if sys.argv[-1] == "statue":
    statue()
elif sys.argv[-1] == "well":
    well()
else:
    raise ValueError("Choose statue or well")
