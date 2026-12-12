"""Blender: F:\\blender\\blender.exe -b --python-exit-code 1 -P Tools/blender/props/wall_slot.py

The trader's slot (package X): a hewn stone surround that juts out of a maze wall, with a
dark, low opening through it, at about chest height. Units are metres, Z up; the wall face
is the plane y = 0, the surround stands in front of it toward -Y (the corridor), and the
origin is on the floor under the middle of the opening.

Two objects: "Frame" (stone, gets the Rock064 rubble scan in Unity) and "Void" (the sides
and back of the opening, gets the charred scan so the hole reads dark). UVs are a box
projection at 1 m so the tiling scans keep their scale.
"""
import math
import os
import random

import bpy
import bmesh
from mathutils import Vector

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Project", "Models", "Props", "wall_slot", "wall_slot.fbx")

SLOT_Z = 1.15          # middle of the opening above the floor
SLOT_W = 0.46          # opening width
SLOT_H = 0.26          # opening height
DEPTH = 0.30           # how far the surround stands out of the wall
FRAME_W = 1.00         # outer width of the surround
FRAME_BOTTOM = 0.74
FRAME_TOP = 1.58
SILL_LIP = 0.06        # the sill stands this much further out
BACK = 0.004           # the back of the void sits this far in front of the wall face

rng = random.Random(7)


def block(name, x0, x1, y0, y1, z0, z1, bevel=0.018, rough=0.006):
    """A hewn block: a bevelled box with its corners nudged so it does not look machined."""
    mesh = bpy.data.meshes.new(name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((
            x0 if v.co.x < 0 else x1,
            y0 if v.co.y < 0 else y1,
            z0 if v.co.z < 0 else z1,
        ))
        # Leave the face against the wall flat so it sits flush.
        if v.co.y < -0.001:
            v.co += Vector((rng.uniform(-rough, rough), rng.uniform(-rough, rough) * 0.5, rng.uniform(-rough, rough)))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, profile=0.6, affect="EDGES")
    bm.to_mesh(mesh)
    bm.free()
    return obj


def quad(bm, a, b, c, d):
    verts = [bm.verts.new(p) for p in (a, b, c, d)]
    bm.faces.new(verts)


def void():
    """The inside of the opening: its four sides and its back, facing into the hole."""
    mesh = bpy.data.meshes.new("Void")
    obj = bpy.data.objects.new("Void", mesh)
    bpy.context.collection.objects.link(obj)
    bm = bmesh.new()
    x0, x1 = -SLOT_W * 0.5, SLOT_W * 0.5
    z0, z1 = SLOT_Z - SLOT_H * 0.5, SLOT_Z + SLOT_H * 0.5
    yb, yf = -BACK, -DEPTH - 0.002
    # Back (seen from the corridor, so it faces -Y).
    quad(bm, (x0, yb, z0), (x1, yb, z0), (x1, yb, z1), (x0, yb, z1))
    # Floor of the opening (faces up), ceiling (faces down), sides (face inward).
    quad(bm, (x0, yf, z0), (x1, yf, z0), (x1, yb, z0), (x0, yb, z0))
    quad(bm, (x0, yb, z1), (x1, yb, z1), (x1, yf, z1), (x0, yf, z1))
    quad(bm, (x0, yb, z0), (x0, yb, z1), (x0, yf, z1), (x0, yf, z0))
    quad(bm, (x1, yf, z0), (x1, yf, z1), (x1, yb, z1), (x1, yb, z0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    # recalc_face_normals points them out of the box; the hole is seen from inside.
    for poly in mesh.polygons:
        poly.flip()
    return obj


def box_uv(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.cube_project(cube_size=1.0, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    for poly in obj.data.polygons:
        poly.use_smooth = False


def join(objects, name):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = name
    obj.data.name = name
    return obj


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    half = FRAME_W * 0.5
    sx0, sx1 = -SLOT_W * 0.5, SLOT_W * 0.5
    sz0, sz1 = SLOT_Z - SLOT_H * 0.5, SLOT_Z + SLOT_H * 0.5
    front = -DEPTH

    stones = [
        # The sill: a long stone that stands out further and carries what is passed through.
        block("sill", -half - 0.04, half + 0.04, front - SILL_LIP, 0.0, FRAME_BOTTOM, sz0, bevel=0.022, rough=0.008),
        # Corbel under the sill.
        block("corbel", -0.22, 0.22, front * 0.7, 0.0, FRAME_BOTTOM - 0.16, FRAME_BOTTOM, bevel=0.02, rough=0.01),
        # Jambs beside the opening.
        block("jamb_l", -half, sx0, front, 0.0, sz0, sz1, rough=0.007),
        block("jamb_r", sx1, half, front, 0.0, sz0, sz1, rough=0.007),
        # The lintel, a little deeper than the jambs, and a weathered cap stone on it.
        block("lintel", -half - 0.02, half + 0.02, front - 0.02, 0.0, sz1, FRAME_TOP - 0.12, bevel=0.022, rough=0.009),
        block("cap", -half + 0.06, half - 0.06, front + 0.06, 0.0, FRAME_TOP - 0.12, FRAME_TOP, bevel=0.03, rough=0.012),
    ]
    for stone in stones:
        box_uv(stone)
    frame = join(stones, "Frame")
    hole = void()
    box_uv(hole)

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    frame.select_set(True)
    hole.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=OUT,
        use_selection=True,
        object_types={"MESH"},
        bake_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        mesh_smooth_type="FACE",
        path_mode="RELATIVE",
        add_leaf_bones=False,
        bake_anim=False,
    )
    tris = sum(len(o.data.polygons) for o in (frame, hole))
    print("EXPORT wall_slot: %d faces -> %s" % (tris, OUT))


if __name__ == "__main__":
    main()
