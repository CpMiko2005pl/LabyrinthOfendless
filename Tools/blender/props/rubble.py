"""Fallen masonry for the rubble piles: dressed ashlar blocks that came down from
the walls, with worn arrises, chipped corners and broken faces, a block split in
two, a slab, a column drum and two loose chips.

Every piece is modelled as a solid: a bevelled box (or drum) is voxel-remeshed,
its arrises are eroded by noise, corners are knocked off and faces broken along
rough fracture surfaces (vertices beyond a noisy plane are pulled back onto it),
remeshed again to clean the folds, then decimated to a game mesh (LOD0) and a
coarse one (LOD1). No texture of its own: in Unity the pieces are merged per
fragment and drawn with the walls' Rock064 scan, projected in world space.

Vertex colour (linear, per vertex): r = ambient occlusion from the piece itself
(crevices, the crack of the split block), g = convexity (worn arrises), b = 1,
a = 1. Unity reads them in Labyrinth/Prop with the _RUBBLE keyword.

blender -b -P rubble.py            writes Models/Props/rubble/rubble_pieces.fbx
blender -b -P rubble.py -- preview also renders previews to the scratch folder
"""
import os
import random
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from proplib import *  # noqa: E402,F403
from mathutils.bvhtree import BVHTree  # noqa: E402

VOXEL = 0.011


# ---------------------------------------------------------------- noise

def fbm(p, octaves=4, lac=2.1, gain=0.5):
    total, amp, freq = 0.0, 1.0, 1.0
    for _ in range(octaves):
        total += noise.noise(p * freq) * amp
        amp *= gain
        freq *= lac
    return total


# ---------------------------------------------------------------- solids

def new_object(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def beveled_box(name, sx, sy, sz, bevel):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=2.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
    bmesh.ops.bevel(bm, geom=list(bm.edges) + list(bm.verts), offset=bevel, offset_type="OFFSET",
                    segments=3, profile=0.5, affect="EDGES", clamp_overlap=True)
    return new_object(name, bm)


def drum(name, radius, length, bevel, sides=40):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=sides,
                          radius1=radius, radius2=radius, depth=length)
    # Lying along X.
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "Y"))
    rim = [e for e in bm.edges if all(abs(abs(v.co.x) - length / 2) < 1e-4 for v in e.verts)]
    bmesh.ops.bevel(bm, geom=rim, offset=bevel, offset_type="OFFSET", segments=3, profile=0.5,
                    affect="EDGES", clamp_overlap=True)
    return new_object(name, bm)


def remesh(ob, size=VOXEL):
    md = ob.modifiers.new("rm", "REMESH")
    md.mode = "VOXEL"
    md.voxel_size = size
    md.adaptivity = 0.0
    md.use_smooth_shade = False
    select_only(ob)
    bpy.ops.object.modifier_apply(modifier=md.name)


# ---------------------------------------------------------------- shaping

def erode_arrises(ob, half, depth, seed, reach=0.045):
    """Knock small chips out of the edges of a box-like solid: vertices close to two or
    three of its faces sink inward by a noisy amount."""
    off = Vector((seed * 3.1, seed * 7.7, seed * 1.3))
    me = ob.data
    for v in me.vertices:
        c = v.co
        near = [max(0.0, 1.0 - (h - abs(x)) / reach) for x, h in zip(c, half)]
        near.sort(reverse=True)
        edge = near[0] * near[1]
        if edge <= 0.0:
            continue
        n = noise.noise(c * 9.0 + off) * 0.6 + noise.noise(c * 23.0 + off) * 0.4
        chip = max(0.0, n + 0.15) * depth * edge
        if chip > 0.0:
            v.co = c - c.normalized() * chip * 1.2
    me.update()


def fracture(ob, point, normal, rough, freq, seed, keep_below=True, span=0.9):
    """Break the solid along a rough surface: the plane (point, normal) offset by fractal
    noise. A cutter slab whose face is that surface is subtracted (or intersected, to keep
    the far side) with the exact boolean, so the break is clean and has no fins."""
    n = Vector(normal).normalized()
    p0 = Vector(point)
    off = Vector((seed * 5.3, seed * 2.9, seed * 8.1))
    bm = bmesh.new()
    res = 72
    bmesh.ops.create_grid(bm, x_segments=res, y_segments=res, size=span)
    for v in bm.verts:
        q = Vector((v.co.x, v.co.y, 0.0))
        v.co.z = (fbm(q * freq + off, 4) * 0.75 + noise.noise(q * freq * 0.35 + off) * 0.6) * rough
    # Close it into a slab reaching far beyond the surface (+Z side).
    faces = list(bm.faces)
    ext = bmesh.ops.extrude_face_region(bm, geom=faces, use_keep_orig=True)
    top = [e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)]
    for v in top:
        v.co.z += 3.0
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    cutter = new_object("cutter", bm)
    rot = Vector((0, 0, 1)).rotation_difference(n).to_matrix().to_4x4()
    transform(cutter, Matrix.Translation(p0) @ rot)
    md = ob.modifiers.new("cut", "BOOLEAN")
    md.operation = "DIFFERENCE" if keep_below else "INTERSECT"
    md.solver = "EXACT"
    md.object = cutter
    select_only(ob)
    bpy.ops.object.modifier_apply(modifier=md.name)
    bpy.data.objects.remove(cutter)


def bow_faces(ob, amp, seed):
    """Dressed faces are never quite flat: a gentle low-frequency swell."""
    off = Vector((seed * 1.7, seed * 4.3, seed * 6.1))
    me = ob.data
    for v in me.vertices:
        nrm = v.normal
        v.co = v.co + nrm * (noise.noise(v.co * 2.2 + off) * amp + noise.noise(v.co * 11.0 + off) * amp * 0.35)
    me.update()


def corner_chips(ob, half, count, rnd, seed):
    corners = [(sx, sy, sz) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
    rnd.shuffle(corners)
    for k, (sx, sy, sz) in enumerate(corners[:count]):
        corner = Vector((sx * half[0], sy * half[1], sz * half[2]))
        normal = Vector((sx * rnd.uniform(0.6, 1.4), sy * rnd.uniform(0.6, 1.4), sz * rnd.uniform(0.6, 1.4))).normalized()
        depth = rnd.uniform(0.06, 0.16)
        fracture(ob, corner - normal * depth, normal, 0.018, 14.0, seed * 10 + k)


# ---------------------------------------------------------------- bakes into colour

def vertex_colours(ob, rays=28, reach=0.22):
    """r: ambient occlusion from the piece itself; g: convexity of the surface."""
    me = ob.data
    depsgraph = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(ob, depsgraph)
    rnd = random.Random(7)
    dirs = []
    for _ in range(rays):
        # cosine-weighted hemisphere around +Z, rotated per vertex
        u, w = rnd.random(), rnd.random()
        r = math.sqrt(u)
        t = 2 * math.pi * w
        dirs.append(Vector((r * math.cos(t), r * math.sin(t), math.sqrt(max(0.0, 1 - u)))))

    neighbours = [[] for _ in me.vertices]
    for e in me.edges:
        a, b = e.vertices
        neighbours[a].append(b)
        neighbours[b].append(a)

    attr = me.color_attributes.get("Col") or me.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
    for v in me.vertices:
        n = v.normal
        rot = Vector((0, 0, 1)).rotation_difference(n)
        origin = v.co + n * 0.003
        hits = 0
        for d in dirs:
            loc, _, _, _ = tree.ray_cast(origin, rot @ d, reach)
            if loc is not None:
                hits += 1
        ao = 1.0 - hits / rays
        conv = 0.0
        nb = neighbours[v.index]
        if nb:
            avg = sum((me.vertices[i].co for i in nb), Vector()) / len(nb)
            spread = sum((me.vertices[i].co - v.co).length for i in nb) / len(nb)
            conv = -(avg - v.co).dot(n) / max(spread, 1e-4)
        attr.data[v.index].color = (ao, max(0.0, min(1.0, 0.5 + conv * 1.6)), 1.0, 1.0)
    me.update()


def finish(ob, tris, name):
    """Decimate to a game mesh, shade by angle, bake the vertex colours; returns (lod0, lod1)."""
    decimate(ob, tris)
    bpy.ops.object.select_all(action="DESELECT")
    for p in ob.data.polygons:
        p.use_smooth = True
    ob.data.set_sharp_from_angle(angle=math.radians(38))
    ob.name = name + "_LOD0"
    ob.data.name = ob.name
    vertex_colours(ob)

    low = ob.copy()
    low.data = ob.data.copy()
    low.name = name + "_LOD1"
    low.data.name = low.name
    bpy.context.scene.collection.objects.link(low)
    decimate(low, max(60, tris // 5))
    low.data.set_sharp_from_angle(angle=math.radians(38))
    vertex_colours(low, rays=16)
    return ob, low


def center(ob):
    to_ground(ob)
    vs = [v.co for v in ob.data.vertices]
    h = max(v.z for v in vs)
    transform(ob, Matrix.Translation((0, 0, -h / 2)))


# ---------------------------------------------------------------- pieces

def ashlar(name, size, seed, chips, broken_end=False, tris=1600):
    rnd = random.Random(seed)
    half = [s / 2 for s in size]
    ob = beveled_box(name, half[0], half[1], half[2], 0.035)
    remesh(ob)
    erode_arrises(ob, half, 0.035, seed)
    corner_chips(ob, half, chips, rnd, seed)
    if broken_end:
        tilt = Vector((1.0, rnd.uniform(-0.45, 0.45), rnd.uniform(-0.5, 0.5))).normalized()
        fracture(ob, Vector((half[0] - rnd.uniform(0.12, 0.22), 0, 0)), tilt, 0.05, 5.5, seed + 77)
    remesh(ob)
    bow_faces(ob, 0.006, seed)
    center(ob)
    return finish(ob, tris, name)


def split_block(name, size, seed, tris=2000):
    """One block broken in two across its length; the halves lie a little apart."""
    rnd = random.Random(seed)
    half = [s / 2 for s in size]
    a = beveled_box(name + "_a", half[0], half[1], half[2], 0.035)
    remesh(a)
    erode_arrises(a, half, 0.03, seed)
    corner_chips(a, half, 2, rnd, seed)
    b = a.copy()
    b.data = a.data.copy()
    bpy.context.scene.collection.objects.link(b)
    plane_n = Vector((1.0, rnd.uniform(-0.3, 0.3), rnd.uniform(-0.35, 0.35))).normalized()
    plane_p = Vector((rnd.uniform(-0.08, 0.08), 0, 0))
    fracture(a, plane_p, plane_n, 0.045, 6.0, seed + 5, keep_below=True)
    fracture(b, plane_p, plane_n, 0.045, 6.0, seed + 5, keep_below=False)
    remesh(a)
    remesh(b)
    # The far half slid away and settled a little lower, turned.
    M = Matrix.Translation(plane_n * 0.06 + Vector((0, 0.02, -0.025))) @ Matrix.Rotation(math.radians(rnd.uniform(5, 9)), 4, "Z") \
        @ Matrix.Rotation(math.radians(rnd.uniform(-4, 4)), 4, "Y")
    transform(b, M)
    select_only([a, b])
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    bow_faces(ob, 0.005, seed)
    center(ob)
    return finish(ob, tris, name)


def column_drum(name, radius, length, seed, tris=1800):
    rnd = random.Random(seed)
    ob = drum(name, radius, length, 0.03)
    remesh(ob)
    # Chipped rims and one end broken off at a slant.
    off = Vector((seed, seed * 2, seed * 3))
    for v in ob.data.vertices:
        c = v.co
        rim = max(0.0, 1.0 - (length / 2 - abs(c.x)) / 0.05) * max(0.0, 1.0 - (radius - Vector((0, c.y, c.z)).length) / 0.05)
        if rim > 0:
            n = noise.noise(c * 10.0 + off)
            d = max(0.0, n + 0.2) * 0.04 * rim
            v.co = Vector((c.x - math.copysign(d, c.x), c.y * (1 - d / radius), c.z * (1 - d / radius)))
    ob.data.update()
    tilt = Vector((1.0, rnd.uniform(-0.6, 0.6), rnd.uniform(-0.6, 0.6))).normalized()
    fracture(ob, Vector((length / 2 - rnd.uniform(0.08, 0.16), 0, 0)), tilt, 0.05, 5.0, seed + 3)
    for k in range(2):
        a = rnd.uniform(0, 2 * math.pi)
        n = Vector((rnd.choice((-1, 1)) * 0.6, math.cos(a), math.sin(a))).normalized()
        fracture(ob, n * (radius - rnd.uniform(0.04, 0.09)), n, 0.015, 14.0, seed + 20 + k)
    remesh(ob)
    bow_faces(ob, 0.004, seed)
    center(ob)
    return finish(ob, tris, name)


def chip(name, size, seed, tris=160):
    """A fist- to head-sized spall knocked off a block: flat broken faces meeting at
    sharp edges, one face still dressed."""
    rnd = random.Random(seed)
    half = [s / 2 for s in size]
    ob = beveled_box(name, half[0], half[1], half[2], 0.01)
    remesh(ob, 0.006)
    for k in range(5):
        n = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.2, 1))).normalized()
        reach = abs(n.x) * half[0] + abs(n.y) * half[1] + abs(n.z) * half[2]
        keep = ob.data.copy()
        before = len(ob.data.vertices)
        fracture(ob, n * reach * rnd.uniform(0.5, 0.78), n, 0.008, 18.0, seed + k)
        if len(ob.data.vertices) < before * 0.45:
            # The exact boolean sometimes eats a small solid whole; skip that cut.
            print("SKIP cut", name, k)
            old = ob.data
            ob.data = keep
            bpy.data.meshes.remove(old)
        else:
            bpy.data.meshes.remove(keep)
    remesh(ob, 0.006)
    center(ob)
    return finish(ob, tris, name)


def build():
    reset()
    pieces = []
    pieces += ashlar("rubble_ashlar", (1.0, 0.62, 0.52), 11, chips=3)
    pieces += ashlar("rubble_broken", (0.92, 0.6, 0.5), 23, chips=2, broken_end=True)
    pieces += ashlar("rubble_cube", (0.66, 0.6, 0.55), 37, chips=4, tris=1400)
    pieces += split_block("rubble_split", (1.1, 0.58, 0.5), 41)
    pieces += ashlar("rubble_slab", (1.2, 0.62, 0.3), 53, chips=3, broken_end=True, tris=1500)
    pieces += column_drum("rubble_drum", 0.38, 1.0, 61)
    pieces += chip("rubble_chip_a", (0.32, 0.24, 0.18), 71)
    pieces += chip("rubble_chip_b", (0.26, 0.22, 0.2), 83)
    for o in pieces:
        o.data.materials.clear()
        o.data.materials.append(bpy.data.materials.get("rubble") or bpy.data.materials.new("rubble"))
    path = os.path.join(PROPS, "rubble", "rubble_pieces.fbx")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    select_only(pieces)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", use_mesh_modifiers=True, use_tspace=False,
                             colors_type="LINEAR", path_mode="RELATIVE", add_leaf_bones=False, bake_anim=False)
    for o in pieces:
        print(f"PIECE {o.name}: {triangles(o)} tris, dims {tuple(round(x, 3) for x in dims(o))}")
    print("EXPORT", path)
    if "preview" in args():
        lod0 = [o for o in pieces if o.name.endswith("_LOD0")]
        for i, o in enumerate(lod0):
            transform(o, Matrix.Translation(((i % 4) * 1.4 - 2.1, (i // 4) * 1.3, 0)))
        for o in pieces:
            o.hide_render = o.name.endswith("_LOD1")
        preview(lod0, "rubble_pieces", view=(0.9, -1.4, 0.9), lens=40)


if __name__ == "__main__":
    # Other scripts (wall_roots.py) import the modelling helpers above.
    build()
