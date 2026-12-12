"""Blender 5.1: blender -b --factory-startup --python-exit-code 1 -P Tools/blender/props/throwables.py

The pickups of package S, one mesh each, in metres with the pivot on the ground:
  Stone  - the Poly Haven scan stone_01 (CC0), its LOD1, scaled to a 9.5 cm throwing stone.
  Flare  - a road flare: a 24 cm tube with a cap on the -X end; the +X end is the one that burns.
  Chalk  - two worn sticks of chalk lying side by side.
Flare and chalk get UVs in metres over the scans they wear (ambientCG Plastic014B and
Plaster002), so the grain keeps its real size.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import proplib as prop

OUT = os.path.join(prop.ROOT, "Assets", "_Project", "Resources", "Supplies")
STONE_SCAN = os.path.join(prop.ROOT, "Assets", "_Project", "Models", "Props", "stone_01", "stone_01_1k.fbx")


def link(bm, name):
    data = bpy.data.meshes.new(name)
    bm.to_mesh(data)
    bm.free()
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    return obj


def tube(bm, x0, x1, radius, segments, rings, wear=0.0, seed=0):
    """A closed cylinder along X from x0 to x1, its ends rounded by `wear` metres."""
    verts = []
    for i in range(rings + 1):
        t = i / rings
        x = x0 + (x1 - x0) * t
        # Worn ends: the radius drops toward each end over the last `wear` metres.
        edge = min(x - x0, x1 - x) if wear > 0 else 1.0
        shrink = 1.0 if wear <= 0 or edge >= wear else math.sqrt(max(0.0, 1.0 - (1.0 - edge / wear) ** 2))
        row = []
        for j in range(segments):
            a = math.tau * j / segments
            # A few tenths of a millimetre of unevenness, so it does not look turned on a lathe.
            r = radius * shrink * (1.0 + 0.025 * math.sin(a * 3 + seed + x * 90) * (1.0 if wear > 0 else 0.3))
            row.append(bm.verts.new((x, r * math.cos(a), r * math.sin(a))))
        verts.append(row)

    for i in range(rings):
        for j in range(segments):
            k = (j + 1) % segments
            bm.faces.new((verts[i][j], verts[i][k], verts[i + 1][k], verts[i + 1][j]))

    for row, flip in ((verts[0], True), (verts[-1], False)):
        centre = bm.verts.new((row[0].co.x, 0.0, 0.0))
        for j in range(segments):
            k = (j + 1) % segments
            face = (centre, row[k], row[j]) if flip else (centre, row[j], row[k])
            bm.faces.new(face)


def metric_uv(obj, tile):
    """UVs in metres: around the tube and along it, `tile` metres per texture."""
    mesh = obj.data
    layer = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        centre = poly.center
        ends = abs(poly.normal.x) > 0.7
        for loop in poly.loop_indices:
            co = mesh.vertices[mesh.loops[loop].vertex_index].co
            if ends:
                u, v = co.y, co.z
            else:
                angle = math.atan2(co.z, co.y)
                # Keep a face from wrapping across the seam.
                if math.atan2(centre.z, centre.y) - angle > math.pi:
                    angle += math.tau
                elif angle - math.atan2(centre.z, centre.y) > math.pi:
                    angle -= math.tau
                u, v = angle * 0.0135, co.x
            layer.data[loop].uv = (u / tile + 0.5, v / tile + 0.5)


def finish(obj, name):
    prop.select_only([obj])
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    prop.to_ground(obj, centre=True)
    obj.name = obj.data.name = name
    prop.PROPS = OUT
    prop.export(obj, "", name)


def stone():
    bpy.ops.import_scene.fbx(filepath=STONE_SCAN)
    lods = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    keep = next(o for o in lods if o.name.endswith("LOD1"))
    for o in lods:
        if o is not keep:
            bpy.data.objects.remove(o, do_unlink=True)
    prop.select_only([keep])
    bpy.context.view_layer.objects.active = keep
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    size = max(keep.dimensions)
    keep.scale = (0.095 / size,) * 3
    finish(keep, "Stone")


def flare():
    bm = bmesh.new()
    # The paper tube; the burning +X end is cut square, the -X end wears the cap.
    tube(bm, -0.12, 0.12, 0.0135, 24, 12)
    # The cap with the striker, a little wider, over the -X end.
    tube(bm, -0.133, -0.098, 0.0152, 24, 3)
    obj = link(bm, "Flare")
    metric_uv(obj, 0.45)
    finish(obj, "Flare")


def chalk():
    bm = bmesh.new()
    tube(bm, -0.038, 0.038, 0.0056, 16, 10, wear=0.006, seed=1)
    obj = link(bm, "Chalk")
    second = bmesh.new()
    tube(second, -0.03, 0.033, 0.0056, 16, 9, wear=0.008, seed=4)
    other = link(second, "Chalk2")
    other.location = (0.004, 0.0125, 0.0)
    other.rotation_euler = (0.0, 0.0, math.radians(9))
    prop.select_only([obj, other])
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.join()
    metric_uv(obj, 0.25)
    finish(obj, "Chalk")


for build in (stone, flare, chalk):
    prop.reset()
    build()
