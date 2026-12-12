"""Blender: F:\blender\blender.exe -b --python-exit-code 1 -P Tools/blender/props/hideout_door.py

A plank door and a separate bar. Units are metres, Z up. The export bakes Y-up
so Unity imports the hinge at the origin, the door extending along +X, facing +Z.
UVs are a plain box unwrap so a wood scan tiles across the planks.
"""
import os
import bpy

ROOT = os.path.normpath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Project", "Models", "Props", "hideout_door", "hideout_door.fbx")


def box(name, center, size):
    bpy.ops.mesh.primitive_cube_add(location=center)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = (size[0] * 0.5, size[1] * 0.5, size[2] * 0.5)
    bpy.ops.object.transform_apply(scale=True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.cube_project(cube_size=1.2)
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def join(objects, name):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    bpy.context.active_object.name = name
    return bpy.context.active_object


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    planks = []
    width = 0.28
    for index in range(4):
        x = 0.05 + width * 0.5 + index * (width + 0.02)
        planks.append(box("plank%d" % index, (x, 0.0, 1.16), (width, 0.045, 2.30)))
    planks.append(box("rail_top", (0.64, 0.012, 2.08), (1.16, 0.03, 0.12)))
    planks.append(box("rail_bottom", (0.64, 0.012, 0.28), (1.16, 0.03, 0.12)))
    join(planks, "Door")
    box("Bar", (0.64, 0.045, 1.25), (1.05, 0.05, 0.07))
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
