"""Renders the footprint decal atlas for the ash land (DESIGN 3.5).

Run: F:\\blender\\blender.exe --background --python Tools/blender/footprints/make_prints.py

Output: Assets/_Project/Resources/Footprints/T_Footprints.png, a 2x2 atlas of
1024x1024. Unity UV origin is bottom-left, so the tiles are:
  bottom-left  boot, left foot     bottom-right boot, right foot
  top-left     bare, left foot     top-right    bare, right foot
In every tile the toe points to image right (+u, the walker's heading) and
image up (+v) is the walker's right, matching FootprintView.

A print is flat shapes rendered top-down with emission materials whose grey is
broken up by noise, so the look is exact and light-independent but grainy like
ash: a rim of pushed-up ash round a darker compressed sole, the silhouettes
roughened by a noise displacement, loose specks scattered round the edge.
The design (docs/krainy/popielisko.md section 2) wants the print DARKER than
the ash ground (sRGB about 0.62, 0.60, 0.57), a multiplier of about 0.55:
muse15 measured the first atlas at sole sRGB about 0.58 and rim about 0.87,
which read as pale white outlines on the ash, so the emission greys here are
now well below the ground and the alpha edge is feathered after the render,
so a print reads as pressed-in ash and not as a sticker. (The numbers below
are linear emission values; the Standard view transform turns them into
roughly their square root in the saved sRGB PNG.) Seeded randomness only, so
the atlas is the same on every run.
"""

import math
import os
import random

import bpy

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Project", "Resources", "Footprints", "T_Footprints.png")

TILE = 0.36  # metres covered by one tile; a print is about 0.30 m long
RNG = random.Random(1977)


def grainy(name, low, high, scale=22.0):
    """Emission material whose grey wanders between low and high with fine noise."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    out = nodes["Material Output"]
    emit = nodes.new("ShaderNodeEmission")
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = scale
    noise.inputs["Detail"].default_value = 6.0
    noise.inputs["Roughness"].default_value = 0.9
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (low, low, low, 1.0)
    ramp.color_ramp.elements[1].color = (high, high, high, 1.0)
    mat.node_tree.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    mat.node_tree.links.new(ramp.outputs["Color"], emit.inputs["Color"])
    mat.node_tree.links.new(emit.outputs["Emission"], out.inputs["Surface"])
    return mat


RIM = None
SOLE = None
TREAD = None
ROCK_TEX = None


def roughen(obj, strength=0.009):
    """Noise displacement, so no silhouette is a clean ellipse."""
    mod = obj.modifiers.new("AshRough", "DISPLACE")
    mod.texture = ROCK_TEX
    mod.strength = strength
    mod.mid_level = 0.5
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def disc(name, cx, cy, rx, ry, z, mat, rot=0.0, rough=0.005):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=40, ring_count=20, location=(cx, cy, z))
    obj = bpy.context.object
    obj.name = name
    obj.scale = (rx, ry, 0.004)
    obj.rotation_euler[2] = rot
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    obj.data.materials.append(mat)
    if rough > 0.0:
        roughen(obj, rough)
    return obj


def bar(name, cx, cy, sx, sy, z, mat, rot=0.0):
    bpy.ops.mesh.primitive_cube_add(location=(cx, cy, z))
    obj = bpy.context.object
    obj.name = name
    obj.scale = (sx / 2.0, sy / 2.0, 0.003)
    obj.rotation_euler[2] = rot
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    obj.data.materials.append(mat)
    return obj


def specks(cx, cy, tag, count=70):
    """Loose ash grains kicked loose around the print, densest at the rim."""
    for i in range(count):
        ang = RNG.uniform(0.0, math.tau)
        rad = 0.085 + abs(RNG.gauss(0.0, 0.030))
        # Clamped inside the tile, or a speck would show up in a neighbour print.
        x = cx + max(-0.168, min(0.168, math.cos(ang) * rad * 1.35))
        y = cy + max(-0.168, min(0.168, math.sin(ang) * rad * 0.72))
        r = RNG.uniform(0.0012, 0.0042)
        mat = RIM if RNG.random() < 0.65 else SOLE
        disc(tag + f"Speck{i}", x, y, r, r * RNG.uniform(0.6, 1.0), 0.002, mat, rough=0.0)


def boot(cx, cy, side, tag):
    """side: +1 left foot (inner side toward +Y), -1 right foot."""
    s = side
    z_rim, z_sole, z_tread = 0.000, 0.004, 0.008
    disc(tag + "RimBall", cx + 0.055, cy, 0.105, 0.062, z_rim, RIM, rough=0.014)
    disc(tag + "RimHeel", cx - 0.095, cy, 0.062, 0.052, z_rim, RIM, rough=0.014)
    disc(tag + "RimWaist", cx - 0.015, cy - s * 0.010, 0.075, 0.044, z_rim, RIM, rough=0.014)
    disc(tag + "Ball", cx + 0.055, cy, 0.095, 0.053, z_sole, SOLE)
    disc(tag + "Heel", cx - 0.095, cy, 0.053, 0.044, z_sole, SOLE)
    disc(tag + "Waist", cx - 0.015, cy - s * 0.012, 0.068, 0.032, z_sole, SOLE)
    # Tread: broken bars across forefoot and heel, gaps and jitter like worn rubber in ash.
    for i, dx in enumerate((0.118, 0.078, 0.038)):
        for j, (off, ln) in enumerate(((-0.022, 0.038), (0.020, 0.034))):
            bar(tag + f"TreadF{i}{j}", cx + dx + RNG.uniform(-0.002, 0.002),
                cy + off + RNG.uniform(-0.002, 0.002), 0.015, ln, z_tread, TREAD,
                rot=math.radians(RNG.uniform(2, 9)) * s)
    for i, dx in enumerate((-0.075, -0.112)):
        bar(tag + f"TreadH{i}", cx + dx, cy + RNG.uniform(-0.002, 0.002), 0.015, 0.058,
            z_tread, TREAD, rot=math.radians(RNG.uniform(-3, 3)))
    specks(cx, cy, tag)


def bare(cx, cy, side, tag):
    s = side
    z_rim, z_sole = 0.000, 0.004
    disc(tag + "RimBall", cx + 0.045, cy, 0.082, 0.054, z_rim, RIM, rough=0.014)
    disc(tag + "RimHeel", cx - 0.095, cy, 0.048, 0.042, z_rim, RIM, rough=0.014)
    disc(tag + "Ball", cx + 0.045, cy, 0.072, 0.046, z_sole, SOLE)
    disc(tag + "Heel", cx - 0.095, cy, 0.040, 0.035, z_sole, SOLE)
    disc(tag + "Bridge", cx - 0.028, cy - s * 0.026, 0.055, 0.016, z_sole, SOLE,
         rot=math.radians(-8) * s)
    toes = [(0.128, 0.030, 0.020), (0.138, 0.008, 0.014), (0.136, -0.012, 0.012),
            (0.128, -0.030, 0.010), (0.115, -0.045, 0.008)]
    for i, (dx, dy, r) in enumerate(toes):
        disc(tag + f"ToeRim{i}", cx + dx, cy + s * dy, r * 1.55, r * 1.3, z_rim, RIM, rough=0.003)
        disc(tag + f"Toe{i}", cx + dx, cy + s * dy, r * 1.25, r, z_sole, SOLE, rough=0.003)
    specks(cx, cy, tag)


def feather_alpha(path, radius=5):
    """Box-blur the alpha channel (two passes) so the print's edge melts into
    the ash instead of ending in a hard sticker line; RGB is left alone, the
    ground shows through the softened rim."""
    import numpy as np

    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    alpha = px[:, :, 3]

    def blur(a, r):
        # Separable running-sum box blur, edge-clamped.
        pad = np.pad(a, ((0, 0), (r, r)), mode="edge")
        c = np.cumsum(pad, axis=1)
        c = np.pad(c, ((0, 0), (1, 0)))
        a = (c[:, 2 * r + 1:] - c[:, :-(2 * r + 1)]) / (2 * r + 1)
        pad = np.pad(a, ((r, r), (0, 0)), mode="edge")
        c = np.cumsum(pad, axis=0)
        c = np.pad(c, ((1, 0), (0, 0)))
        return (c[2 * r + 1:, :] - c[:-(2 * r + 1), :]) / (2 * r + 1)

    px[:, :, 3] = blur(blur(alpha, radius), radius)
    img.pixels[:] = px.ravel().tolist()
    img.filepath_raw = path
    img.save()
    bpy.data.images.remove(img)


def main():
    global RIM, SOLE, TREAD, ROCK_TEX
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # Linear emission; saved as sRGB these come out near rim 0.40, sole 0.30,
    # tread 0.20 -- every part of the print darker than the ash ground even in a
    # shadowed lane (first muse15 pass at rim 0.50 still outlined pale there).
    RIM = grainy("AshRim", 0.08, 0.18)
    SOLE = grainy("AshSole", 0.03, 0.13)
    TREAD = grainy("AshTread", 0.01, 0.06)

    ROCK_TEX = bpy.data.textures.new("AshRoughTex", type="CLOUDS")
    ROCK_TEX.noise_scale = 0.09
    ROCK_TEX.noise_depth = 3

    h = TILE / 2.0
    boot(-h, -h, +1, "BootL")
    boot(+h, -h, -1, "BootR")
    bare(-h, +h, +1, "BareL")
    bare(+h, +h, -1, "BareR")

    bpy.ops.object.camera_add(location=(0.0, 0.0, 1.0))
    cam = bpy.context.object
    cam.rotation_euler = (0.0, 0.0, 0.0)  # looking down -Z, +Y is image up
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = TILE * 2.0
    bpy.context.scene.camera = cam

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1024
    scene.render.resolution_y = 1024
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.filepath = OUT
    scene.view_settings.view_transform = "Standard"

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    bpy.ops.render.render(write_still=True)
    feather_alpha(OUT)
    print("FOOTPRINTS_WROTE", OUT)


if __name__ == "__main__":
    main()

