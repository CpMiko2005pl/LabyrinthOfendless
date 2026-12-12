"""Exports the CC0 raven from OpenGameArt (https://opengameart.org/content/raven-0, raven_0.blend)
for the crows that circle over fresh bodies: mesh, armature and the looping "fly" clip, scaled to a
wingspan of about 1.1 m, and its packed texture as raven.png.

Usage: blender -b raven_0.blend --python-exit-code 1 -P raven_oga_export.py -- <output folder>
"""
import os
import sys

import bpy

out = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out, exist_ok=True)

WINGSPAN = 1.1
arm = bpy.data.objects["raven_armature"]
mesh = bpy.data.objects["raven_mesh"]
scale = WINGSPAN / max(mesh.dimensions.x, mesh.dimensions.y)

image = bpy.data.images["raven"]
image.filepath_raw = os.path.join(out, "raven.png")
image.file_format = "PNG"
image.save()

# Only the flight loop goes out.
fly = bpy.data.actions["fly"]
for action in list(bpy.data.actions):
    if action != fly:
        bpy.data.actions.remove(action)
arm.animation_data_create()
arm.animation_data.action = fly
bpy.context.scene.frame_start = 0
bpy.context.scene.frame_end = int(fly.frame_range[1])

for obj in list(bpy.data.objects):
    if obj not in (arm, mesh):
        bpy.data.objects.remove(obj)

bpy.ops.export_scene.fbx(
    filepath=os.path.join(out, "raven.fbx"),
    use_selection=False,
    object_types={"ARMATURE", "MESH"},
    global_scale=scale,
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_ALL",
    use_mesh_modifiers=True,
    add_leaf_bones=False,
    bake_anim=True,
    bake_anim_use_all_actions=False,
    bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True,
    path_mode="STRIP",
    axis_forward="-Z",
    axis_up="Y",
)
print("RAVEN scale %.4f, exported to %s" % (scale, out))
