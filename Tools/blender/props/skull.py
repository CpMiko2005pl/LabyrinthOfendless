"""Human skull without the jaw, built from positive and negative metaballs,
then decimated. Faces Blender -Y (Unity +Z). Material: bone.

blender -b -P skull.py
"""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from proplib import *  # noqa: E402,F403


def build():
    reset()
    els = [
        ellipsoid((0, 0.02, 0.072), 0.07, 1.0, 1.3, 0.98),             # cranial vault
        ellipsoid((0, -0.035, 0.07), 0.056, 1.12, 1.0, 1.05),          # forehead
        ellipsoid((0, 0.035, 0.032), 0.058, 1.0, 1.1, 0.75),           # occipital and base
        capsule((-0.04, -0.074, 0.052), (0.04, -0.074, 0.052), 0.011),  # brow ridge
        ellipsoid((0, -0.064, 0.006), 0.027, 1.15, 0.85, 0.95),        # maxilla
        ellipsoid((0, -0.056, -0.016), 0.022, 1.2, 1.0, 0.7),          # tooth-bearing ridge
    ]
    for s in (-1, 1):
        els += [
            ball((s * 0.048, -0.062, 0.02), 0.018),                                  # cheekbone
            capsule((s * 0.05, -0.05, 0.02), (s * 0.067, 0.002, 0.022), 0.0075),     # zygomatic arch
            ball((s * 0.055, 0.022, 0.0), 0.011),                                    # mastoid
        ]
    for k in range(10):                                                              # upper teeth
        a = math.radians(-78 + 156 * k / 9)
        els.append(ball((0.024 * math.sin(a), -0.05 - 0.026 * math.cos(a), -0.025), 0.0058))
    for s in (-1, 1):
        els += [
            ball((s * 0.087, -0.022, 0.036), 0.024, neg=True),                       # temporal hollow
            ball((s * 0.04, -0.083, -0.006), 0.013, neg=True),                       # beside the maxilla
        ]
    els += [
        ellipsoid((0, 0.004, -0.045), 0.05, 1.0, 1.2, 0.8, neg=True),                # underside
    ]
    ob = metaball_mesh("skull", els, res=0.0022)
    # eye sockets and nasal opening: real holes cut with booleans, then a voxel remesh to round the rims
    cutters = []
    for c, sc in (((-0.032, -0.085, 0.042), (0.023, 0.03, 0.021)), ((0.032, -0.085, 0.042), (0.023, 0.03, 0.021)),
                  ((0.0, -0.088, 0.012), (0.0085, 0.022, 0.015))):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=1.0, location=c)
        cut = bpy.context.active_object
        cut.scale = sc
        cutters.append(cut)
    for cut in cutters:
        md = ob.modifiers.new("cut", "BOOLEAN")
        md.operation = "DIFFERENCE"
        md.solver = "EXACT"
        md.object = cut
        select_only(ob)
        bpy.ops.object.modifier_apply(modifier=md.name)
    for cut in cutters:
        bpy.data.objects.remove(cut)
    md = ob.modifiers.new("remesh", "REMESH")
    md.mode = "VOXEL"
    md.voxel_size = 0.0018
    select_only(ob)
    bpy.ops.object.modifier_apply(modifier=md.name)
    md = ob.modifiers.new("smooth", "SMOOTH")
    md.factor = 0.6
    md.iterations = 4
    bpy.ops.object.modifier_apply(modifier=md.name)
    decimate(ob, 3800)
    ob.data.materials.clear()        # the boolean left an empty slot from the cutters
    ob.data.materials.append(material("bone"))
    for p in ob.data.polygons:
        p.material_index = 0
    smart_uv(ob, 66, 0.004)
    smooth(ob, 80)
    to_ground(ob)
    return ob


if __name__ == "__main__":
    ob = build()
    export(ob, "skull", "skull")
    preview(ob, "skull", view=(0.8, -1.4, 0.45))
