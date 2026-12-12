"""Renders the rain streak atlas for Labyrinth/Rain (Blender 5.1, Cycles, run headless).

    blender -b --factory-startup -P Tools/blender/weather/rain_streaks.py -- <hdri.hdr> <out.png>

Eight falling drops of water (glass, IOR 1.333) are photographed with an orthographic
camera while they fall through a 1/60 s shutter, so each becomes the streak a real camera
sees: a thin, bright trail that carries the light of the sky it refracts. They are lit
only by an overcast HDRI. The atlas is 8 tiles side by side, 64 x 512 px each, the drop
falling down the middle of its tile; alpha is how long the drop covered the pixel.

HDRI used for the shipped atlas: Poly Haven "Cobblestone Parish Road" (CC0),
https://dl.polyhaven.org/file/ph-assets/HDRIs/hdr/1k/cobblestone_parish_road_1k.hdr
"""
import math
import os
import random
import sys

import bpy

TILES = 8
TILE_W = 64
TILE_H = 512
# Physical height of one tile: 16 cm, so a pixel is 0.31 mm and a 2 mm drop is 6 px wide.
TILE_HEIGHT_M = 0.16
TILE_WIDTH_M = TILE_HEIGHT_M * TILE_W / TILE_H


def args():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def setup_render(out_path):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    cycles = scene.cycles
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for backend in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = backend
            prefs.get_devices()
            if any(d.type == backend for d in prefs.devices):
                for d in prefs.devices:
                    d.use = d.type == backend
                cycles.device = "GPU"
                break
        except TypeError:
            continue
    # Each pixel of a streak sees its drop for only about 3 % of the shutter, so it takes many
    # samples before the trail is smooth.
    cycles.samples = 8192
    cycles.use_denoising = False
    cycles.max_bounces = 16
    cycles.transmission_bounces = 16
    cycles.transparent_max_bounces = 16
    cycles.caustics_reflective = True
    cycles.caustics_refractive = True

    render = scene.render
    render.resolution_x = TILE_W * TILES
    render.resolution_y = TILE_H
    render.resolution_percentage = 100
    render.film_transparent = True
    cycles.film_transparent_glass = False
    render.use_motion_blur = True
    render.motion_blur_shutter = 1.0
    render.motion_blur_position = "START"
    render.image_settings.file_format = "PNG"
    render.image_settings.color_mode = "RGBA"
    render.image_settings.color_depth = "16"
    render.filepath = out_path
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.frame_start = 1
    scene.frame_end = 2
    scene.frame_set(1)


def setup_world(hdri_path):
    world = bpy.data.worlds.new("Overcast")
    bpy.context.scene.world = world
    world.use_nodes = True
    nodes = world.node_tree.nodes
    links = world.node_tree.links
    nodes.clear()
    coords = nodes.new("ShaderNodeTexCoord")
    mapping = nodes.new("ShaderNodeMapping")
    env = nodes.new("ShaderNodeTexEnvironment")
    env.image = bpy.data.images.load(hdri_path)
    background = nodes.new("ShaderNodeBackground")
    background.inputs["Strength"].default_value = 1.0
    output = nodes.new("ShaderNodeOutputWorld")
    links.new(coords.outputs["Generated"], mapping.inputs["Vector"])
    links.new(mapping.outputs["Vector"], env.inputs["Vector"])
    links.new(env.outputs["Color"], background.inputs["Color"])
    links.new(background.outputs["Background"], output.inputs["Surface"])


def setup_camera():
    data = bpy.data.cameras.new("Camera")
    data.type = "ORTHO"
    data.ortho_scale = TILE_WIDTH_M * TILES  # the wider side of the frame
    camera = bpy.data.objects.new("Camera", data)
    bpy.context.collection.objects.link(camera)
    # Blender front view: the camera at -Y looks toward +Y, X right, Z up.
    camera.location = (0.0, -1.0, 0.0)
    camera.rotation_euler = (math.radians(90.0), 0.0, 0.0)
    bpy.context.scene.camera = camera


def water_material():
    material = bpy.data.materials.new("Water")
    material.use_nodes = True
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    nodes.clear()
    glass = nodes.new("ShaderNodeBsdfGlass")
    glass.inputs["IOR"].default_value = 1.333
    glass.inputs["Roughness"].default_value = 0.0
    output = nodes.new("ShaderNodeOutputMaterial")
    links.new(glass.outputs["BSDF"], output.inputs["Surface"])
    return material


def add_drop(index, rng, material):
    radius = rng.uniform(0.0009, 0.0021)
    # Big drops flatten into a bun as they fall; small ones stay round.
    flatten = 1.0 - 0.18 * (radius - 0.0009) / 0.0012
    bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, radius=radius)
    drop = bpy.context.active_object
    drop.name = "Drop%d" % index
    drop.scale = (1.0, 1.0, flatten)
    bpy.ops.object.shade_smooth()
    drop.data.materials.append(material)

    x = (index + 0.5) * TILE_WIDTH_M - TILE_WIDTH_M * TILES * 0.5
    # Terminal velocity grows with the size of the drop (about 5 to 8 m/s here);
    # over 1/60 s that is a streak of 8 to 13 cm, which fits the 16 cm tile.
    speed = 5.0 + 3.0 * (radius - 0.0009) / 0.0012
    travel = min(speed / 60.0, TILE_HEIGHT_M - 6.0 * radius - 0.012)
    drift = rng.uniform(-0.002, 0.002)
    top = travel * 0.5
    drop.location = (x - drift * 0.5, 0.0, top)
    drop.keyframe_insert("location", frame=1)
    drop.location = (x + drift * 0.5, 0.0, top - travel)
    drop.keyframe_insert("location", frame=2)
    # A falling drop oscillates between a bun and an egg, about 60 to 140 times a second for
    # these sizes, so its glint swells and fades along the streak a few times.
    frequency = rng.uniform(60.0, 140.0) * (0.0015 / radius) ** 1.5
    phase = rng.uniform(0.0, 2.0 * math.pi)
    amplitude = rng.uniform(0.15, 0.28)
    steps = 24
    for step in range(steps + 1):
        t = step / steps
        wobble = amplitude * math.sin(phase + 2.0 * math.pi * frequency * t / 60.0)
        drop.scale = (1.0 + wobble, 1.0 + wobble, flatten * (1.0 - wobble))
        drop.keyframe_insert("scale", frame=1.0 + t)
    try:
        drop.cycles.motion_steps = 7  # enough steps through the shutter to follow the wobble
    except AttributeError:
        print("warning: no per-object motion steps in this Blender; the wobble is coarser")
    make_linear(drop)
    return radius, travel


def fcurves_of(obj):
    """Every F-curve of an object's action, in the old (action.fcurves) and the layered
    (Blender 4.4+: layers -> strips -> channel bags) layout."""
    action = obj.animation_data.action
    curves = list(getattr(action, "fcurves", []) or [])
    for layer in getattr(action, "layers", []):
        for strip in layer.strips:
            for bag in getattr(strip, "channelbags", []):
                curves.extend(bag.fcurves)
    return curves


def make_linear(obj):
    curves = fcurves_of(obj)
    for curve in curves:
        for key in curve.keyframe_points:
            key.interpolation = "LINEAR"
    print("%s: %d curves set to linear" % (obj.name, len(curves)))


def main():
    hdri, out_path = args()[:2]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # The drop must fall at an even speed through the shutter, or the streak brightens at its ends.
    bpy.context.preferences.edit.keyframe_new_interpolation_type = "LINEAR"
    setup_render(os.path.abspath(out_path))
    setup_world(os.path.abspath(hdri))
    setup_camera()
    material = water_material()
    rng = random.Random(1977)
    for i in range(TILES):
        radius, travel = add_drop(i, rng, material)
        print("drop %d: radius %.2f mm, streak %.1f cm" % (i, radius * 1000.0, travel * 100.0))
    bpy.ops.render.render(write_still=True)
    print("saved", out_path)


main()
