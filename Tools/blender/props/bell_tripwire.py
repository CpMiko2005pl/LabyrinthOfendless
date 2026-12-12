"""Bell tripwire kit: the line the Hunters string across a corridor.

  tripwire_stake  - hewn wooden stake driven into the ground, crooked, with a groove and a few
                    turns of cord and a knot at 0.22 m. Origin on the ground in the stake axis
                    (Unity y = 0 is ground level); the pointed foot is 8 cm below it.
  tripwire_cord_1m - twisted two-strand cord, x = 0..1 m (Unity +X), axis at height 0, origin at the start.
                    No thickening at the ends: scale it along X in Unity (3-4 x).
  tripwire_bell   - small forged sheep-bell with a clapper, ear and 5 cm of string. Origin = top end of
                    the string (the point of suspension); the bell hangs down (Unity -Y).

Materials: wet_wood / dirty_cloth (existing sets), brass_pot_02 (Poly Haven scan, .jpg files, so
its material is built here with the right paths, plus a dark patina tint).

blender -b -P bell_tripwire.py
"""
import os
import random
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import proplib  # noqa: E402
from proplib import *  # noqa: E402,F403

BRASS = "brass_pot_02"
BRASS_DIR = os.path.join(PROPS, "brass_pot_02", "textures")
FOLDER = "bell_tripwire"
# part of the scan atlas that is clean, blotchy metal (u0, v0, u1, v1)
BRASS_REGION = (0.04, 0.04, 0.38, 0.38)
BRASS_TINT = (0.50, 0.46, 0.30, 1.0)   # dulls the pinkish scan to old, dark brass


def brass_material():
    if BRASS in proplib._mats:
        return proplib._mats[BRASS]
    m = bpy.data.materials.new(BRASS)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")

    def img(kind, data):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(os.path.join(BRASS_DIR, f"{BRASS}_{kind}_1k.jpg"), check_existing=True)
        if data:
            n.image.colorspace_settings.name = "Non-Color"
        return n
    d, a, nm = img("diff", False), img("arm", True), img("nor_gl", True)
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(a.outputs["Color"], sep.inputs["Color"])
    ao = nt.nodes.new("ShaderNodeMix")
    ao.data_type = "RGBA"
    ao.blend_type = "MULTIPLY"
    ao.inputs[0].default_value = 1.0
    bc = nt.nodes.new("ShaderNodeBrightContrast")
    bc.inputs["Contrast"].default_value = 0.35
    nt.links.new(d.outputs["Color"], bc.inputs["Color"])
    hs = nt.nodes.new("ShaderNodeHueSaturation")
    hs.inputs["Saturation"].default_value = 0.45
    nt.links.new(bc.outputs["Color"], hs.inputs["Color"])
    nt.links.new(hs.outputs["Color"], ao.inputs[6])
    nt.links.new(sep.outputs[0], ao.inputs[7])
    tint = nt.nodes.new("ShaderNodeMix")
    tint.data_type = "RGBA"
    tint.blend_type = "MULTIPLY"
    tint.inputs[0].default_value = 1.0
    nt.links.new(ao.outputs[2], tint.inputs[6])
    tint.inputs[7].default_value = BRASS_TINT
    nt.links.new(tint.outputs[2], bsdf.inputs["Base Color"])
    rough = nt.nodes.new("ShaderNodeMath")   # old brass: never mirror-bright
    rough.operation = "MAXIMUM"
    rough.inputs[1].default_value = 0.42
    nt.links.new(sep.outputs[1], rough.inputs[0])
    nt.links.new(rough.outputs[0], bsdf.inputs["Roughness"])
    nt.links.new(sep.outputs[2], bsdf.inputs["Metallic"])
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    proplib._mats[BRASS] = m
    return m


# ---------------------------------------------------------------- helpers

def peanut(R):
    """Two-strand rope section (two touching lobes), 6 points, counter-clockwise."""
    return [(R, 0.0), (0.46 * R, 0.54 * R), (-0.46 * R, 0.54 * R), (-R, 0.0), (-0.46 * R, -0.54 * R),
            (0.46 * R, -0.54 * R)]


def revolve(mb, rings, n=16, ratio=1.0, center=(0.0, 0.0), mat=0, group="main", cyclic=False,
            cap_first=False, cap_last=False):
    """Lathe round the vertical axis. rings = [(radius, z)]; x radius r, y radius r * ratio."""
    rows = [[mb.bm.verts.new(V(center[0] + r * math.cos(2 * math.pi * j / n),
                               center[1] + r * ratio * math.sin(2 * math.pi * j / n), z))
             for j in range(n)] for r, z in rings]
    L = len(rings)
    s = [0.0]
    for i in range(1, L + (1 if cyclic else 0)):
        a, b = Vector(rings[i % L]), Vector(rings[i - 1])
        s.append(s[-1] + (a - b).length)
    k = (1 + ratio) * 0.5
    faces = []
    for i in range(L - 1 + (1 if cyclic else 0)):
        i1 = (i + 1) % L
        for j in range(n):
            j1 = (j + 1) % n
            u0, u1 = 2 * math.pi * j / n, 2 * math.pi * (j + 1) / n
            faces.append(mb.face((rows[i][j], rows[i][j1], rows[i1][j1], rows[i1][j]),
                                 ((u0 * rings[i][0] * k, s[i]), (u1 * rings[i][0] * k, s[i]),
                                  (u1 * rings[i1][0] * k, s[i + 1]), (u0 * rings[i1][0] * k, s[i + 1])), mat))
    mb.islands.append(Island(faces, group))
    for on, row in ((cap_first, rows[0]), (cap_last, rows[-1])):
        if on:
            f = mb.face(row, [(v.co.x, v.co.y) for v in row], mat)
            mb.islands.append(Island([f], group))


def sphere(mb, c, r, n=8, mat=0, group="main", squash=1.0):
    """Low-poly ball: 4 rings and two cap polygons."""
    rings = [(r * math.sin(t), c.z - r * squash * math.cos(t)) for t in (math.radians(a) for a in (32, 75, 105, 148))]
    revolve(mb, rings, n, 1.0, (c.x, c.y), mat, group, cap_first=True, cap_last=True)


def pack_at(mb, groups, max_s=None, region=(0, 0, 1, 1), rotate=False):
    """Pack the groups; with max_s the density is capped (1 UV unit = 1/max_s m) so small
    props do not blow up the texture."""
    s = mb.pack(region=region, groups=groups, margin=0.008, rotate=rotate)
    if max_s is not None and s > max_s:
        k = max_s / s
        faces = [f for isl in mb.islands if isl.group in groups for f in isl.faces]
        for f in faces:
            for lp in f.loops:
                lp[mb.uv].uv = (region[0] + (lp[mb.uv].uv.x - region[0]) * k, region[1] + (lp[mb.uv].uv.y - region[1]) * k)
    return s


def finish(mb, name, mats, angle, soft_mat=None):
    bmesh.ops.recalc_face_normals(mb.bm, faces=mb.bm.faces)
    ob = mb.obj(name, mats)
    smooth(ob, angle)
    if soft_mat is not None:  # rope / string stay round while the hewn wood keeps its facets
        me = ob.data
        used = {i: set() for i in range(len(me.edges))}
        for p in me.polygons:
            for ei in [me.loops[l].edge_index for l in p.loop_indices]:
                used[ei].add(p.material_index)
        sharp = me.attributes["sharp_edge"]
        for ei, ms in used.items():
            if ms == {soft_mat}:
                sharp.data[ei].value = False
    return ob


# ---------------------------------------------------------------- stake

LEAN = (0.050, -0.022)
KNOT_Z = 0.22


def axis_at(z):
    return V(LEAN[0] * z + 0.0028 * math.sin(11 * z + 1.0), LEAN[1] * z + 0.0020 * math.sin(8 * z), z)


def build_stake(seed=5):
    mb = MB()
    rnd = random.Random(seed)
    prof = prof_round(6, 1.0, jit=0.16, rnd=rnd)
    # (z, radius): pointed foot 8 cm under the ground, a groove (the notch) round 0.205..0.2375, bevelled top
    stations = [(-0.080, 0.0035), (-0.060, 0.0085), (-0.035, 0.0150), (-0.010, 0.0190), (0.030, 0.0205),
                (0.090, 0.0200), (0.150, 0.0204), (0.196, 0.0199), (0.2035, 0.0158), (0.2125, 0.0148),
                (0.221, 0.0147), (0.2295, 0.0148), (0.2385, 0.0156), (0.2455, 0.0198), (0.275, 0.0201),
                (0.310, 0.0193), (0.3165, 0.0172), (0.3200, 0.0140)]
    P = [axis_at(z) for z, _ in stations]
    sc = [(r * (1 + rnd.uniform(-0.05, 0.05)) * 1.06, r * (1 + rnd.uniform(-0.05, 0.05)) * 0.9) for _, r in stations]
    mb.sweep(P, prof, scale=lambda i, n: sc[i], caps=(True, True), up=V(1, 0, 0), mat=0, group="wood", twist=0.5)
    # cord: comes in from +X, three turns in the groove, tail with a knot
    rcord = 0.0030
    rg = 0.0147 + rcord * 0.85
    z0, pitch, turns, steps = 0.2078, 0.0073, 3.0, 27
    path = []
    for x in (0.050, 0.030):
        path.append(axis_at(z0) + V(x, 0, 0.0))
    for i in range(steps + 1):
        t = turns * i / steps
        z = z0 + pitch * t
        ph = 2 * math.pi * t
        path.append(axis_at(z) + V(rg * math.cos(ph), rg * math.sin(ph), 0))
    zend = z0 + pitch * turns
    path += [axis_at(zend) + V(rg + 0.010, -0.002, -0.002), axis_at(zend) + V(rg + 0.022, -0.006, -0.007)]
    mb.sweep(path, prof_round(5, 1.0, jit=0.06, rnd=rnd), scale=lambda i, n: rcord * (1.0 if i < n - 3 else 0.75 - 0.2 * (i - n + 3)),
             mat=1, group="cloth")
    # knot where the cord is tied off, on the front of the groove
    sphere(mb, axis_at(zend - 0.003) + V(rg + 0.006, 0, 0), 0.0062, 8, mat=1, group="cloth", squash=0.9)
    pack_at(mb, {"wood"}, 1.0)
    pack_at(mb, {"cloth"}, 1.0)
    return finish(mb, "tripwire_stake", ["wet_wood", "dirty_cloth"], 40, soft_mat=1)


# ---------------------------------------------------------------- cord

def build_cord():
    mb = MB()
    n = 49
    P = [V(i / (n - 1), 0, 0) for i in range(n)]
    mb.sweep(P, peanut(0.0035), caps=(True, True), up=V(0, 0, 1), twist=2 * math.pi * 8, mat=0, group="cord")
    pack_at(mb, {"cord"}, 1.0)
    return finish(mb, "tripwire_cord_1m", ["dirty_cloth"], 85)


# ---------------------------------------------------------------- bell

ZT = -0.0615      # top of the bell crown
OUTER = [(0.0038, 0.0000), (0.0078, 0.0012), (0.0102, 0.0045), (0.0114, 0.0110), (0.0128, 0.0210),
         (0.0148, 0.0330), (0.0172, 0.0430), (0.0194, 0.0510), (0.0206, 0.0555), (0.0214, 0.0577),
         (0.0220, 0.0586), (0.0226, 0.0588)]
THICK = 0.0013
OVAL = 0.72


def build_bell(seed=3):
    brass_material()
    mb = MB()
    rnd = random.Random(seed)
    # shell: outer surface, rim, inner surface (offset by the wall thickness), closed round the crown hole
    inner = []
    for i, (r, d) in enumerate(OUTER):
        a, b = Vector(OUTER[max(i - 1, 0)]), Vector(OUTER[min(i + 1, len(OUTER) - 1)])
        t = (b - a).normalized()
        nr = Vector((t.y, -t.x))
        inner.append((r - nr.x * THICK, d - nr.y * THICK))
    rings = [(r, ZT - d) for r, d in OUTER] + [(r, ZT - d) for r, d in reversed(inner)]
    revolve(mb, rings, 20, OVAL, (0, 0), 0, "shell", cyclic=True)
    # rivet collar through the crown, ear loop standing on it
    mb.sweep([V(0, 0, ZT - 0.0012), V(0, 0, ZT + 0.0026)], prof_round(6, 0.0043), caps=(True, True), up=V(1, 0, 0),
             mat=0, group="ear")
    rl, cz = 0.0052, ZT + 0.0070
    loop = [V(rl * math.sin(a), 0, cz - rl * math.cos(a)) for a in [2 * math.pi * k / 10 for k in range(10)]]
    mb.sweep(loop, prof_round(5, 0.0012), closed=True, up=V(0, 1, 0), mat=0, group="ear")
    # clapper: rod through the crown and a ball
    heart_z = ZT - 0.0585
    mb.sweep([V(0, 0, ZT + 0.0035), V(0.0004, 0, ZT - 0.03), V(0, 0, heart_z)], prof_round(5, 0.0013), caps=(True, True),
             up=V(1, 0, 0), mat=0, group="heart")
    sphere(mb, V(0.0, 0.0, heart_z - 0.002), 0.0056, 8, mat=0, group="heart")
    # string: from the suspension point (origin) down to the knot on the ear
    knot_z = cz + rl - 0.0006
    N = 11
    S = [V(0.0007 * math.sin(i * 0.9), 0.0006 * math.sin(i * 0.7 + 1), (knot_z) * i / (N - 1)) for i in range(N)]
    S[0] = V(0, 0, 0)
    mb.sweep(S, peanut(0.0026), caps=(True, True), up=V(0, 1, 0), twist=2 * math.pi * 1.3, mat=1, group="string")
    sphere(mb, V(0, 0, knot_z - 0.0004), 0.0044, 8, mat=1, group="string", squash=0.85)
    pack_at(mb, {"shell", "ear", "heart"}, region=BRASS_REGION)
    pack_at(mb, {"string"}, 1.0)
    ob = finish(mb, "tripwire_bell", [BRASS, "dirty_cloth"], 50, soft_mat=1)
    return ob


# ---------------------------------------------------------------- preview scene

def instance(src, loc, rot=(0, 0, 0), scale=(1, 1, 1), name=None, data=None):
    ob = bpy.data.objects.new(name or src.name, data or src.data)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = rot
    ob.scale = scale
    return ob


def above_ground(ob):
    """Copy of a mesh with everything under z = 0 cut off (the buried foot), for the preview only."""
    me = ob.data.copy()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0), plane_no=(0, 0, 1),
                           clear_inner=True)
    bm.to_mesh(me)
    bm.free()
    return me


def closeup(name, target, offset, size=800, lens=85):
    sc = bpy.context.scene
    cd = bpy.data.cameras.new("cc")
    cd.lens = lens
    cam = bpy.data.objects.new("cc", cd)
    sc.collection.objects.link(cam)
    cam.location = Vector(target) + Vector(offset)
    cam.rotation_euler = (-Vector(offset)).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    sc.render.resolution_x = sc.render.resolution_y = size
    sc.render.filepath = os.path.join(SCRATCH, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("PREVIEW", sc.render.filepath)


def build_set():
    reset()
    stake, cord, bell = build_stake(), build_cord(), build_bell()
    cut = above_ground(stake)
    objs = [instance(stake, (0, 0, 0), name="stakeA", data=cut),
            instance(stake, (1.2, 0, 0), (0, 0, math.pi), name="stakeB", data=cut),
            instance(cord, (0, 0, KNOT_Z), scale=(1.2, 1, 1))]
    for x, rot in ((0.33, (0.03, 0.10, 0.4)), (0.62, (-0.05, -0.06, 1.9)), (0.89, (0.04, 0.05, -0.8))):
        objs.append(instance(bell, (x, 0, KNOT_Z), rot, name="bell"))
    for o in (stake, cord, bell):
        bpy.data.objects.remove(o)
    bpy.context.view_layer.update()
    return objs


if __name__ == "__main__":
    for fn, nm in ((build_stake, "tripwire_stake"), (build_cord, "tripwire_cord_1m"), (build_bell, "tripwire_bell")):
        reset()
        export(fn(), FOLDER, nm)
    objs = build_set()
    preview(objs, "tripwire_preview", view=(0.25, -1.0, 0.38), lens=50, samples=48)
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = 1280, 640
    sc.render.filepath = os.path.join(SCRATCH, "tripwire_preview_wide.png")
    bpy.ops.render.render(write_still=True)
    print("PREVIEW", sc.render.filepath)
    closeup("tripwire_close_bell", (0.62, 0, 0.16), (0.18, -0.32, 0.06))
    closeup("tripwire_close_stake", (0.0, 0, 0.2), (0.22, -0.30, 0.12))
