"""Turns a Poly Haven scan into game meshes: the scan's most detailed mesh is joined,
its transforms applied, set on the ground (lowest point at zero, centred in X and Y) and
reduced by collapse decimation to two levels of detail, which keeps its UVs, so the
scan's own textures (Models/Props/<name>/textures, 1K) still fit. The levels are
exported as <name>_LOD0 and <name>_LOD1 into Models/Props/<name>/<name>.fbx with the
scan's material name, the way Tools/Labyrinth/Build Prop Set reads every scanned prop.

blender -b -P decimate_scan.py -- <scan.fbx> <name> <LOD0 triangles> <LOD1 triangles>

Used for root_cluster_01 (225 thousand triangles) and dead_tree_trunk (100 thousand).
"""
import os
import sys
import bpy
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from proplib import args, reset, select_only, decimate, triangles, to_ground, export, dims  # noqa: E402


def main():
    a = args()
    source, name, lod0, lod1 = a[0], a[1], int(a[2]), int(a[3])
    reset()
    bpy.ops.import_scene.fbx(filepath=source)
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]

    # A scan with levels of detail of its own: keep the most detailed one.
    named = [o for o in meshes if "LOD" in o.name.upper()]
    if named:
        best = min(named, key=lambda o: o.name.upper().split("LOD")[-1])
        meshes = [o for o in meshes if o not in named] + [best]

    select_only(meshes)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(meshes) > 1:
        bpy.ops.object.join()
    body = bpy.context.view_layer.objects.active
    for o in list(bpy.context.scene.objects):
        if o != body:
            bpy.data.objects.remove(o, do_unlink=True)

    to_ground(body)
    body.location = (0.0, 0.0, 0.0)
    print(f"SCAN {name}: {triangles(body)} tris, dims {tuple(round(x, 3) for x in dims(body))}")

    coarse = body.copy()
    coarse.data = body.data.copy()
    bpy.context.scene.collection.objects.link(coarse)

    decimate(body, lod0)
    decimate(coarse, lod1)
    body.name = name + "_LOD0"
    body.data.name = name + "_LOD0"
    coarse.name = name + "_LOD1"
    coarse.data.name = name + "_LOD1"
    for o in (body, coarse):
        for poly in o.data.polygons:
            poly.use_smooth = True
    export([body, coarse], name, name)


main()
