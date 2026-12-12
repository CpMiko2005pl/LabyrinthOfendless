"""Blender 5.1: blender -b --factory-startup --python-exit-code 1 -P Tools/blender/props/barriers.py [-- preview]
(preview also renders both models to the scratch folder of proplib.preview)

The barriers of package Z, for the 4 m passage between two corridor nodes (the gap in a 2 m
wall strip, pillar face to pillar face). Blender X runs across the passage, Y along the
corridor, Z up; the origin is the middle of the passage on the floor.

  Resources/Barriers/Gate.fbx
    Frame  - two iron guide channels on the pillar faces, 6.9 m tall, and an oak lintel
             across their tops held by iron brackets. Materials: rusty_iron, wet_wood.
    Grate  - the portcullis, 3.86 m wide and 3.9 m tall: square bars with spiked feet, flat
             straps and rivets. Origin at its feet; the game raises it 2.6 m. rusty_iron.
  Resources/Barriers/Collapse.fbx
    Prop   - an oak post with a head plank, wedged under the broken lintel. wet_wood.
    Hang_0..Hang_5 - the masonry the post holds up: two split slabs meeting in a sag over
             the middle and blocks lying on them, each its own object (origin at its centre)
             so the game can let them fall.
    Pile   - the heap the collapse leaves across the passage: ashlar blocks laid in a mound
             filling the 4 m channel from wall to wall, chips over it, buried blocks dropped
             (74 kept, 29.6k triangles with the rest). Top 3.4 m, at least 2.57 m over the
             whole width of the passage, slopes reaching about 3.3 m along the corridor each
             way. No collider of its own: give it a steep prism (about 4 x 3 m, ridge 3 m,
             faces steeper than the slope limit) so nothing stands on it or mantles over.
             The printout lists the heap's height in five columns across the passage.
The rubble wears no texture: vertex colours (linear) for Labyrinth/Prop with _RUBBLE as the
rubble of the world does: r occlusion and g convexity from Models/Props/rubble (rubble.py),
b sky openness 0.65, a a random value per block. Iron and wood get UVs in metres over the
tiling scans rusty_iron and wet_wood (proplib).
"""
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import proplib as prop  # noqa: E402
from proplib import MB, V, prof_bar, wobble  # noqa: E402

OUT = os.path.join(prop.ROOT, "Assets", "_Project", "Resources", "Barriers")
PIECES = os.path.join(prop.ROOT, "Assets", "_Project", "Models", "Props", "rubble", "rubble_pieces.fbx")

HALF = 2.0            # pillar face to the middle of the passage
GUIDE_H = 6.9         # guide channels, floor to top
GRATE_W = 3.86
GRATE_H = 3.9
BAR = 0.024           # half size of the square bars
BARS = 16


def export(objs, name):
    path = os.path.join(OUT, name + ".fbx")
    os.makedirs(OUT, exist_ok=True)
    prop.select_only(objs)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", use_mesh_modifiers=True, use_tspace=False,
                             colors_type="LINEAR", path_mode="RELATIVE", add_leaf_bones=False, bake_anim=False)
    tris = sum(prop.triangles(o) for o in objs)
    print(f"EXPORT {name}: {len(objs)} objects, {tris} tris -> {path}")


# ---------------------------------------------------------------- gate

def channel(mb, side):
    """A U channel on the pillar face, its open side toward the middle."""
    x = side * HALF
    web = prof_bar(0.012, 0.075, 0.3)
    flange = prof_bar(0.055, 0.01, 0.3)
    mb.sweep([V(x - side * 0.012, 0, 0), V(x - side * 0.012, 0, GUIDE_H)], web, up=V(1, 0, 0))
    for f in (-1, 1):
        mb.sweep([V(x - side * 0.068, f * 0.066, 0), V(x - side * 0.068, f * 0.066, GUIDE_H)], flange, up=V(1, 0, 0))
    for k in range(9):
        z = 0.25 + k * (GUIDE_H - 0.5) / 8
        for f in (-1, 1):
            mb.rivet(V(x - side * 0.068, f * 0.079, z), V(0, f, 0), 0.011, 0.007, seed=k * 5 + f + (3 if side > 0 else 0))


def frame():
    iron = MB()
    for side in (-1, 1):
        channel(iron, side)
        # The brackets that hold the lintel: flat straps bent over it.
        for f in (-1, 1):
            x = side * (HALF - 0.12)
            pts = [V(x, f * 0.19, GUIDE_H - 0.55), V(x, f * 0.19, GUIDE_H + 0.02), V(x, f * 0.02, GUIDE_H + 0.05)]
            iron.sweep(pts, prof_bar(0.045, 0.008, 0.4), up=V(0, f, 0))
            iron.rivet(V(x, f * 0.2, GUIDE_H - 0.42), V(0, f, 0), 0.012, 0.008, seed=side * 9 + f)
    wood = MB()
    lintel = wobble([V(-HALF - 0.02, 0, GUIDE_H - 0.17), V(0, 0, GUIDE_H - 0.19), V(HALF + 0.02, 0, GUIDE_H - 0.16)], 0.01, 2.0, 7)
    wood.sweep(lintel, prof_bar(0.17, 0.17, 0.12), up=V(0, 0, 1), mat=1)
    a = iron.obj("FrameIron", ["rusty_iron"])
    b = wood.obj("FrameWood", ["wet_wood"])
    prop.smooth(a, 35)
    prop.smooth(b, 35)
    prop.select_only([a, b])
    bpy.context.view_layer.objects.active = a
    bpy.ops.object.join()
    a.name = a.data.name = "Frame"
    return a


def grate():
    mb = MB()
    rnd = random.Random(11)
    bar = prof_bar(BAR, BAR, 0.3)
    straps = (0.28, 1.25, 2.25, 3.2, GRATE_H - 0.06)
    for i in range(BARS):
        x = -GRATE_W / 2 + 0.05 + i * (GRATE_W - 0.1) / (BARS - 1)
        pts = [V(x, 0, 0.1 + rnd.uniform(0, 0.015))] + [V(x, 0, z) for z in (0.6, 1.4, 2.2, 3.0)] + [V(x, 0, GRATE_H - 0.02)]
        pts = wobble(pts, 0.006, 2.0, 40 + i, pin_ends=True)
        mb.sweep(pts, bar, up=V(1, 0, 0), twist=rnd.uniform(-0.12, 0.12))
        # Spiked foot: the bar tapers to a blunt point.
        foot = [V(pts[0].x, 0, pts[0].z + 0.002), V(pts[0].x, 0, pts[0].z - 0.05), V(pts[0].x, 0, 0.0)]
        mb.sweep(foot, bar, scale=lambda k, n: 1.0 - 0.75 * k / (n - 1), up=V(1, 0, 0))
    strap = prof_bar(0.012, 0.045, 0.4)
    for k, z in enumerate(straps):
        for f in (-1, 1):
            y = f * (BAR + 0.012)
            pts = wobble([V(-GRATE_W / 2, y, z), V(0, y, z), V(GRATE_W / 2, y, z)], 0.004, 3.0, 90 + k * 2 + f, pin_ends=True)
            mb.sweep(pts, strap, up=V(0, 1, 0))
        for i in range(0, BARS, 1):
            x = -GRATE_W / 2 + 0.05 + i * (GRATE_W - 0.1) / (BARS - 1)
            mb.rivet(V(x, BAR + 0.024, z), V(0, 1, 0), 0.012, 0.007, seed=k * 31 + i)
            mb.rivet(V(x, -BAR - 0.024, z), V(0, -1, 0), 0.012, 0.007, seed=k * 37 + i)
    ob = mb.obj("Grate", ["rusty_iron"])
    prop.smooth(ob, 35)
    return ob


# ---------------------------------------------------------------- rubble

def load_pieces():
    bpy.ops.import_scene.fbx(filepath=PIECES)
    pieces = {}
    for o in list(bpy.context.scene.objects):
        if o.type == "MESH":
            prop.select_only([o])
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
            o.hide_set(True)
            pieces[o.name] = o
    return pieces


def copy_piece(src, name, size, rnd):
    """A copy of a piece stretched to `size` (x, y, z) metres, its colours given a block value."""
    ob = src.copy()
    ob.data = src.data.copy()
    ob.name = ob.data.name = name
    bpy.context.scene.collection.objects.link(ob)
    ob.hide_set(False)
    d = ob.dimensions
    ob.data.transform(Matrix.Diagonal((size[0] / d.x, size[1] / d.y, size[2] / d.z, 1.0)))
    centre = sum((v.co for v in ob.data.vertices), Vector()) / len(ob.data.vertices)
    ob.data.transform(Matrix.Translation(-centre))
    ob.data.update()
    block = rnd.random()
    col = ob.data.color_attributes["Col"]
    for c in col.data:
        r, g, _, _ = c.color
        c.color = (r, g, 0.65, block)
    return ob


def place(ob, location, rotation):
    ob.location = location
    ob.rotation_euler = rotation


def hang(pieces, rnd):
    """The broken lintel the post holds up: two split slabs sagging to the middle and four blocks on them."""
    out = []
    slab = pieces["rubble_split_LOD0"]
    for k, side in enumerate((-1, 1)):
        ob = copy_piece(slab, f"Hang_{k}", (2.35, 0.78, 0.55), rnd)
        # Each slab sags from its pillar down to the middle, onto the head plank.
        tilt = -side * math.radians(14 + k * 3)
        place(ob, V(side * 1.02, 0.02 * side, 4.02 - 0.05 * k), (0.0, tilt, 0.0))
        out.append(ob)
    for k, (x, z, src, size) in enumerate(((-1.25, 4.62, "rubble_ashlar_LOD0", (1.05, 0.7, 0.6)),
                                            (0.25, 4.38, "rubble_cube_LOD0", (0.72, 0.68, 0.62)),
                                            (1.3, 4.64, "rubble_broken_LOD0", (0.95, 0.72, 0.58)),
                                            (-0.35, 4.25, "rubble_chip_a_LOD0", (0.42, 0.32, 0.28)))):
        ob = copy_piece(pieces[src], f"Hang_{k + 2}", size, rnd)
        place(ob, V(x, rnd.uniform(-0.12, 0.12), z), (rnd.uniform(-0.1, 0.1), rnd.uniform(-0.2, 0.2), rnd.uniform(-0.3, 0.3)))
        out.append(ob)
    return out


def post():
    wood = MB()
    rnd = random.Random(5)
    base = V(0.32, 0.05, 0.0)
    top = V(0.18, -0.02, 3.42)
    wood.sweep(wobble([base, (base + top) * 0.5, top], 0.015, 2.0, 3), prof_bar(0.11, 0.11, 0.18), up=V(1, 0, 0))
    # The head plank under the sag, and a wedge driven between them.
    head = [V(-0.55, 0.0, 3.5), V(0.9, 0.0, 3.47)]
    wood.sweep(head, prof_bar(0.07, 0.13, 0.15), up=V(0, 0, 1))
    wood.sweep([V(0.1, 0.0, 3.43), V(0.36, 0.0, 3.43)], prof_bar(0.03, 0.08, 0.2), up=V(0, 0, 1),
               scale=lambda k, n: (1.0, 1.0) if k == 0 else (0.4, 1.0))
    # A foot block on the floor where the post stands.
    wood.sweep([V(0.32 - 0.25, 0.05, 0.06), V(0.32 + 0.25, 0.05, 0.06)], prof_bar(0.06, 0.15, 0.2), up=V(0, 0, 1))
    ob = wood.obj("Prop", ["wet_wood"])
    prop.smooth(ob, 35)
    return ob


def pile(pieces, rnd):
    """The heap a collapse leaves: blocks lying every which way in a mound with a 45 degree
    slope, filling the channel from wall to wall, chips scattered over it. Placed, not
    simulated: blocks may sink into each other as fallen masonry does."""
    kinds = [("rubble_ashlar_LOD1", (1.0, 0.52, 0.62)), ("rubble_cube_LOD1", (0.66, 0.56, 0.6)),
             ("rubble_split_LOD1", (1.18, 0.55, 0.64)), ("rubble_broken_LOD1", (0.83, 0.51, 0.61)),
             ("rubble_slab_LOD1", (1.14, 0.31, 0.62)), ("rubble_drum_LOD1", (0.9, 0.76, 0.76))]

    def ground(y):
        return max(0.0, 3.15 - abs(y) * 1.0)

    blocks = []
    layers = ((0.28, 2.9, 5), (0.8, 2.4, 5), (1.32, 1.9, 4), (1.84, 1.4, 4), (2.36, 0.9, 4), (2.85, 0.45, 3))
    i = 0
    for z, reach, across in layers:
        along = max(1, int(round(reach * 2 / 0.9)))
        for a in range(along):
            for c in range(across):
                src, size = kinds[rnd.randrange(len(kinds))]
                k = rnd.uniform(0.85, 1.2)
                ob = copy_piece(pieces[src], f"block_{i}", tuple(s * k for s in size), rnd)
                y = -reach + (a + 0.5) * (reach * 2 / along) + rnd.uniform(-0.2, 0.2)
                x = -HALF + 0.15 + (c + 0.5) * ((2 * HALF - 0.3) / across) + rnd.uniform(-0.15, 0.15)
                # Blocks on the slope lean with it.
                lean = math.copysign(0.45, -y) if abs(y) > 0.5 else 0.0
                place(ob, V(x, y, z + rnd.uniform(-0.08, 0.12)),
                      (lean + rnd.uniform(-0.35, 0.35), rnd.uniform(-0.35, 0.35), rnd.uniform(0, 6.3)))
                blocks.append(ob)
                i += 1
    for i in range(22):
        src = "rubble_chip_a_LOD0" if i % 2 else "rubble_chip_b_LOD0"
        k = rnd.uniform(0.9, 1.7)
        size = pieces[src].dimensions
        ob = copy_piece(pieces[src], f"chip_{i}", (size.x * k, size.y * k, size.z * k), rnd)
        y = rnd.uniform(-3.4, 3.4)
        place(ob, V(rnd.uniform(-1.8, 1.8), y, ground(y) + 0.05), (rnd.random() * 6, rnd.random() * 6, rnd.random() * 6))
        blocks.append(ob)

    # Every block buried deep inside the heap, where no one will ever see it, is dropped.
    bpy.context.view_layer.update()

    def top_of(ob):
        return max((ob.matrix_world @ v.co).z for v in ob.data.vertices)

    def cell(ob):
        return (int(math.floor(ob.location.x / 0.8)), int(math.floor(ob.location.y / 0.8)))

    surface = {}
    for ob in blocks:
        surface[cell(ob)] = max(surface.get(cell(ob), 0.0), top_of(ob))
    kept = [ob for ob in blocks if top_of(ob) >= surface[cell(ob)] - 0.75]
    for ob in blocks:
        if ob not in kept:
            bpy.data.objects.remove(ob, do_unlink=True)
    prop.select_only(kept)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.context.view_layer.objects.active = kept[0]
    bpy.ops.object.join()
    heap = bpy.context.object
    heap.name = heap.data.name = "Pile"
    zs = [v.co.z for v in heap.data.vertices]
    ys = [v.co.y for v in heap.data.vertices]
    print(f"PILE {len(kept)} blocks, top {max(zs):.2f} m, along {min(ys):.2f}..{max(ys):.2f} m")
    for x0 in (-1.6, -0.8, 0.0, 0.8, 1.6):
        top = max((v.co.z for v in heap.data.vertices if abs(v.co.x - x0) < 0.4 and abs(v.co.y) < 0.8), default=0.0)
        low = min((max((v.co.z for v in heap.data.vertices if abs(v.co.x - x0) < 0.4 and abs(v.co.y - y0) < 0.3), default=0.0)
                   for y0 in (-0.9, -0.45, 0.0, 0.45, 0.9)))
        print(f"PILE column x={x0:+.1f}: top {top:.2f} m, lowest over the passage {low:.2f} m")
    return heap


def gate_model():
    prop.reset()
    a = frame()
    b = grate()
    export([a, b], "Gate")
    if "preview" in prop.args():
        prop.preview([a, b], "barrier_gate", view=(1.6, -2.4, 0.9), lens=24)


def collapse_model():
    prop.reset()
    rnd = random.Random(1977)
    pieces = load_pieces()
    hanging = hang(pieces, rnd)
    heap = pile(pieces, rnd)
    wood = post()
    for o in list(pieces.values()):
        bpy.data.objects.remove(o, do_unlink=True)
    # Each hanging block keeps its own origin at its centre, where it sits.
    export([wood] + hanging + [heap], "Collapse")
    if "preview" in prop.args():
        heap.location.y = 6.5
        prop.preview([wood] + hanging + [heap], "barrier_collapse", view=(2.2, -2.0, 0.8), lens=22)


if "collapse-only" not in prop.args():
    gate_model()
collapse_model()
