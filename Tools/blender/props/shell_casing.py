"""Blender: F:\blender\blender.exe -b --python-exit-code 1 -P Tools/blender/props/shell_casing.py

A 9 mm casing, metres, Z up. The export bakes Y-up so the open mouth points along +Y in Unity.
UVs are a box unwrap so the brass pot scan tiles across the metal.
"""
import os
import bpy

ROOT = os.path.normpath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Project", "VFX", "Shell", "shell_casing.fbx")


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.0046, depth=0.019, location=(0.0, 0.0, 0.0095))
    body = bpy.context.active_object
    body.name = "Casing"
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.cube_project(cube_size=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")
    # A rim at the base, slightly wider.
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.0051, depth=0.0016, location=(0.0, 0.0, 0.0008))
    rim = bpy.context.active_object
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.cube_project(cube_size=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    rim.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    bpy.context.active_object.name = "Casing"
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=OUT,
        use_selection=True,
        bake_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        path_mode="RELATIVE",
    )
    print("Wrote", OUT)


if __name__ == "__main__":
    main()
