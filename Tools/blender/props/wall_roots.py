"""Roots that burst the walls of the Dead Forest: five pieces, each a breach in the
masonry with living wood growing out of it.

A piece is modelled at the foot of a wall whose face is the plane y = 0 (the wall
behind it, y > 0) and stands on the floor z = 0; Blender -Y (out of the wall) becomes
Unity +Z and the origin stays at the middle of the wall foot (PropSetBuilder keeps it).

What a piece holds, in one mesh with three materials:
  bark_willow_02  the roots: tubes swept along smooth paths with a radius that swells
                  at the breach, tapers, forks and carries knots; the cross-section is
                  displaced by stretched noise into the furrows of bark and twists along
                  the root. UVs run round (whole texture repeats) and along (1.1 m per
                  repeat), so the scan's fibres follow the wood.
  rubble          the masonry: wall blocks pushed out of line round the breach, tilted,
                  chipped and standing proud of the face; fallen blocks and spalls at the
                  foot; paving slabs heaved up where a root dives under the floor. Drawn
                  with the walls' Rock064 scan in world space (Labyrinth/Prop _RUBBLE), so
                  the vertex colour carries r = ambient occlusion, g = convexity,
                  b = 0.55 (sky openness of a corridor), a = a random value per block.
  root_gap        the dark gap the roots come out of and the black earth they push up.

Every root starts inside the wall (hidden behind its face), comes out of the gap,
runs down the face pressed into it, spreads over the floor and dives under it. The
modelled mesh is LOD0; LOD1 and LOD2 are decimated from it.

blender -b -P wall_roots.py               writes Models/Props/wall_roots/roots_*.fbx
blender -b -P wall_roots.py -- preview    also renders previews to the scratch folder
blender -b -P wall_roots.py -- only=mass  builds one piece
"""
import os
import random
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from proplib import *  # noqa: E402,F403
import rubble as R  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

TILE = 1.1
BARK, STONE, GAP = 0, 1, 2
MATS = ("bark_willow_02", "rubble", "root_gap")
TEX = os.path.join(PROPS, "wall_roots", "textures")
TAU = 2 * math.pi


# ---------------------------------------------------------------- paths

def spline(ctrl, step):
    """Catmull-Rom through the control points, resampled every `step` metres."""
    ctrl = [Vector(c) for c in ctrl]
    c = [ctrl[0] + (ctrl[0] - ctrl[1])] + ctrl + [ctrl[-1] + (ctrl[-1] - ctrl[-2])]
    pts = []
    for i in range(1, len(c) - 2):
        p0, p1, p2, p3 = c[i - 1], c[i], c[i + 1], c[i + 2]
        for k in range(10):
            t = k / 10
            pts.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                              + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
    pts.append(ctrl[-1])
    length = sum((b - a).length for a, b in zip(pts, pts[1:]))
    return lerp_path(pts, max(3, round(length / step)))


# ---------------------------------------------------------------- wood

class Wood:
    """Collects the root tubes of a piece in one bmesh."""

    def __init__(self, seed):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.rnd = random.Random(seed)

    def tube(self, ctrl, radius, sides=10, step=0.07, knots=0, v0=0.0, ridges=0.14):
        """A root along the control points; radius(t) for t = 0..1 of its length.
        Returns the resampled path and its radii, for forks to start from."""
        rnd = self.rnd
        P = spline(ctrl, step)
        n = len(P)
        T = [(P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized() for i in range(n)]
        h = Vector((0, 0, 1)) if abs(T[0].z) < 0.9 else Vector((1, 0, 0))
        N = [(h - T[0] * h.dot(T[0])).normalized()]
        for i in range(1, n):
            q = N[-1] - T[i] * N[-1].dot(T[i])
            N.append(q.normalized() if q.length > 1e-6 else N[-1])
        L = [0.0]
        for i in range(1, n):
            L.append(L[-1] + (P[i] - P[i - 1]).length)
        total = max(L[-1], 1e-6)

        off = Vector((rnd.uniform(0, 90), rnd.uniform(0, 90), rnd.uniform(0, 90)))
        twist = rnd.uniform(0.5, 1.3) * rnd.choice((-1, 1))
        lumps = [(rnd.uniform(0.12, 0.88) * total, rnd.uniform(0.12, 0.3), rnd.uniform(0, TAU)) for _ in range(knots)]
        wraps = max(1, round(TAU * radius(0.0) / TILE * 1.5))
        radii = []
        rings = []
        for i in range(n):
            t = L[i] / total
            r = radius(t)
            radii.append(r)
            B = T[i].cross(N[i])
            swell = 1.0 + 0.12 * noise.noise(Vector((0, 0, (L[i] + v0) * 1.3)) + off)
            ring = []
            for j in range(sides):
                a0 = TAU * j / sides
                a = a0 + twist * L[i]
                d = N[i] * math.cos(a) + B * math.sin(a)
                # Furrows: noise stretched along the root, fine across it.
                q = Vector((math.cos(a0) * 2.4, math.sin(a0) * 2.4, (L[i] + v0) * 0.55)) + off
                ridge = noise.noise(q) * 0.6 + noise.noise(q * 2.9) * 0.3
                k = swell * (1.0 + ridges * ridge)
                for lk, amp, ak in lumps:
                    g = math.exp(-((L[i] - lk) / (0.7 * r + 0.05)) ** 2)
                    k += amp * g * max(0.0, math.cos(a - ak)) ** 2
                p = P[i] + d * (r * k)
                # Lying on the floor a root spreads and flattens.
                if P[i].z < r * 1.6:
                    f = 1.0 - 0.38 * min(1.0, max(0.0, (r * 1.6 - P[i].z) / (r * 1.6)))
                    p = Vector((p.x, p.y, P[i].z + (p.z - P[i].z) * f))
                ring.append(self.bm.verts.new(p))
            rings.append(ring)

        uv = self.uv
        for i in range(n - 1):
            va, vb = (L[i] + v0) / TILE, (L[i + 1] + v0) / TILE
            for j in range(sides):
                j1 = (j + 1) % sides
                f = self.bm.faces.new((rings[i][j], rings[i][j1], rings[i + 1][j1], rings[i + 1][j]))
                f.material_index = BARK
                f.smooth = True
                u0, u1 = j / sides * wraps, (j + 1) / sides * wraps
                for lp, co in zip(f.loops, ((u0, va), (u1, va), (u1, vb), (u0, vb))):
                    lp[uv].uv = co
        for ring, flip in ((rings[0], True), (rings[-1], False)):
            vs = list(reversed(ring)) if flip else ring
            f = self.bm.faces.new(vs)
            f.material_index = BARK
            f.smooth = True
            for lp in f.loops:
                lp[uv].uv = (0.5 + 0.05 * (lp.vert.co.x % 1), 0.5 + 0.05 * (lp.vert.co.z % 1))
        return P, radii, L

    def obj(self, name):
        me = bpy.data.meshes.new(name)
        self.bm.normal_update()
        self.bm.to_mesh(me)
        self.bm.free()
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def taper(r0, end=0.55, swell=1.15):
    """Thick where it leaves the wall, thinner along the way; ends still thick (buried)."""
    return lambda t: r0 * (swell - (swell - end) * t ** 0.8)


def tip(r0):
    """A root that ends in the open: down to a point."""
    return lambda t: r0 * max(0.22, 1.0 - t ** 1.2 * 0.85)


def pressed(r):
    """Depth of a root's middle when it runs pressed into the face of the wall."""
    return -(r * 0.62 + 0.012)


# ---------------------------------------------------------------- roots

def main_root(w, gap, r0, dx, reach, rnd, dive=True, step=0.07, sides=11):
    """From inside the wall through the gap, down the face, over the floor and under it."""
    gx, gz = gap
    x = gx + rnd.uniform(-0.12, 0.12)
    z = gz + rnd.uniform(-0.1, 0.1)
    ctrl = [V(x, 0.3, z + 0.05), V(x, -0.02, z)]
    bulge = r0 + rnd.uniform(0.12, 0.24)
    ctrl.append(V(x + dx * 0.12, -bulge, z - 0.2))
    z -= 0.2
    x += dx * 0.12
    # Down the face, wandering toward its side, pressed into the joints.
    start_x = x
    total = max(0.01, z - r0 * 1.1)
    while z - 0.4 > r0 * 1.1:
        z -= rnd.uniform(0.3, 0.45)
        f = 1.0 - (z - r0 * 1.1) / total
        x = start_x + dx * 1.25 * f ** 0.8 + rnd.uniform(-0.1, 0.1)
        ctrl.append(V(x, pressed(r0 * 0.9) - rnd.uniform(0.0, 0.03), z))
    x = start_x + dx * 1.25
    # The foot: the root bends out over the floor.
    # Out over the floor it lies half sunk in the litter and slips under it at a low angle.
    ctrl.append(V(x + dx * 0.1, -(r0 * 0.9 + 0.06), r0 * 0.55))
    ctrl.append(V(x + dx * 0.45, -reach * 0.55, r0 * 0.3))
    ctrl.append(V(x + dx * 0.75, -reach * 0.9, r0 * 0.18))
    if dive:
        ctrl.append(V(x + dx * 0.9, -reach - 0.45, -r0 * 0.9))
    return w.tube(ctrl, taper(r0), sides=sides, step=step, knots=rnd.randint(1, 3))


def face_fork(w, path, radii, at, rnd, reach_floor=False):
    """A thinner root splitting off a root on the face and running sideways over it."""
    i = max(1, min(len(path) - 2, int(at * len(path))))
    p, r = path[i], radii[i] * rnd.uniform(0.45, 0.65)
    side = rnd.choice((-1, 1))
    span = rnd.uniform(0.6, 1.5)
    drop = rnd.uniform(0.25, 0.8)
    start = V(p.x, p.y + radii[i] * 0.4, p.z)
    ctrl = [start, V(p.x + side * span * 0.3, pressed(r), p.z - drop * 0.2)]
    ctrl.append(V(p.x + side * span * 0.7, pressed(r) - 0.01, p.z - drop * 0.6))
    if reach_floor and p.z - drop < 0.9:
        ctrl.append(V(p.x + side * span, -(r + 0.1), r * 0.6))
        ctrl.append(V(p.x + side * span * 1.2, -(r + 0.45), -r * 1.2))
        return w.tube(ctrl, taper(r, 0.6, 1.0), sides=8, knots=1)
    ctrl.append(V(p.x + side * span, pressed(r * 0.4), p.z - drop))
    return w.tube(ctrl, tip(r), sides=7, knots=rnd.randint(0, 1))


def floor_fork(w, path, radii, rnd):
    """A root splitting off on the floor, spreading sideways and diving."""
    k = [i for i, p in enumerate(path) if 0.0 < p.z < radii[i] * 1.2 and p.y < -0.25]
    if not k:
        return
    i = rnd.choice(k[: max(1, len(k) * 2 // 3)])
    p, r = path[i], radii[i] * rnd.uniform(0.45, 0.6)
    side = rnd.choice((-1, 1))
    span = rnd.uniform(0.5, 1.3)
    out = rnd.uniform(0.0, 0.5)
    ctrl = [V(p.x, p.y, p.z - radii[i] * 0.2), V(p.x + side * span * 0.4, p.y - out * 0.4, r * 0.45),
            V(p.x + side * span * 0.85, p.y - out, r * 0.3), V(p.x + side * span * 1.05, p.y - out - 0.1, -r * 1.5)]
    w.tube(ctrl, taper(r, 0.6, 1.0), sides=8, knots=1)


def rootlet(w, start, length, r, rnd, down=True):
    """A thin root hanging from the gap or a root, pressed to the face."""
    x, y, z = start
    side = rnd.uniform(-0.4, 0.4)
    ctrl = [V(x, y + 0.02, z), V(x + side * 0.3, pressed(r) - 0.005, z - length * 0.35),
            V(x + side * 0.6 + rnd.uniform(-0.1, 0.1), pressed(r) - 0.003, z - length * 0.7),
            V(x + side, pressed(r * 0.3), z - length)]
    w.tube(ctrl, tip(r), sides=5, step=0.06, ridges=0.08)


def arch(w, x, y, r, span, rnd, along=True):
    """A root humping out of the floor and diving back in."""
    d = V(1, 0, 0) if along else V(0, -1, 0)
    s = V(x, y, -r * 1.5)
    ctrl = [s, s + d * span * 0.2 + V(0, 0, r * 1.4), s + d * span * 0.5 + V(0, 0, r * 1.9),
            s + d * span * 0.8 + V(0, rnd.uniform(-0.1, 0.1), r * 1.2), s + d * span + V(0, 0, -r * 1.5)]
    w.tube(ctrl, lambda t: r * (1.0 + 0.15 * math.sin(t * math.pi)), sides=9, knots=1)


# ---------------------------------------------------------------- masonry

_LIB = {}


def block_library():
    """Wall blocks, broken blocks, spalls and a paving slab, modelled once and copied."""
    if _LIB:
        return _LIB
    specs = [
        ("wall_a", (0.62, 0.5, 0.34), 3, False, 520),
        ("wall_b", (0.5, 0.5, 0.31), 2, True, 480),
        ("wall_c", (0.74, 0.5, 0.36), 3, False, 560),
        ("wall_d", (0.44, 0.48, 0.33), 4, True, 440),
        ("slab", (0.62, 0.5, 0.1), 2, True, 260),
        ("spall_a", (0.24, 0.19, 0.14), 4, False, 90),
        ("spall_b", (0.3, 0.22, 0.12), 3, True, 90),
    ]
    for k, (name, size, chips, broken, tris) in enumerate(specs):
        rnd = random.Random(100 + k)
        half = [s / 2 for s in size]
        ob = R.beveled_box("lib_" + name, half[0], half[1], half[2], min(0.03, half[2] * 0.4))
        voxel = 0.012 if size[2] < 0.2 else 0.018
        R.remesh(ob, voxel)
        R.erode_arrises(ob, half, min(0.035, half[2] * 0.5), 100 + k)
        R.corner_chips(ob, half, chips, rnd, 100 + k)
        if broken:
            tilt = Vector((1.0, rnd.uniform(-0.4, 0.4), rnd.uniform(-0.4, 0.4))).normalized()
            R.fracture(ob, Vector((half[0] - rnd.uniform(0.06, 0.14), 0, 0)), tilt, 0.035, 6.0, 300 + k)
        R.remesh(ob, voxel)
        R.bow_faces(ob, 0.005, 100 + k)
        decimate(ob, tris)
        for p in ob.data.polygons:
            p.use_smooth = True
        ob.data.set_sharp_from_angle(angle=math.radians(40))
        ob.hide_render = True
        _LIB[name] = ob
    return _LIB


def stone(name, M, scale=(1, 1, 1), rnd=None):
    lib = block_library()[name]
    ob = lib.copy()
    ob.data = lib.data.copy()
    ob.hide_render = False
    bpy.context.scene.collection.objects.link(ob)
    transform(ob, M @ Matrix.Diagonal(Vector((scale[0], scale[1], scale[2], 1.0))))
    ob["mat"] = STONE
    ob["block"] = (rnd or random).random()
    return ob


def euler(rx, ry, rz):
    return (Matrix.Rotation(math.radians(rz), 4, "Z") @ Matrix.Rotation(math.radians(ry), 4, "Y")
            @ Matrix.Rotation(math.radians(rx), 4, "X"))


def breach_frame(gap, gw, gh, rnd, count, push=(0.05, 0.26)):
    """Wall blocks round the gap, shoved out of the face and out of line. Each block reaches
    half a metre into the wall, so only its front stands proud."""
    gx, gz = gap
    out = []
    a0 = rnd.uniform(0, TAU)
    for k in range(count):
        a = a0 + TAU * k / count + rnd.uniform(-0.25, 0.25)
        name = rnd.choice(("wall_a", "wall_b", "wall_c", "wall_d"))
        sx = rnd.uniform(0.85, 1.15)
        sz = rnd.uniform(0.9, 1.1)
        cx = gx + math.cos(a) * (gw * 0.5 + 0.22 * sx)
        cz = gz + math.sin(a) * (gh * 0.5 + 0.15 * sz)
        if cz < 0.2:
            continue
        # Higher up and just above the gap the roots shoved harder.
        lo, hi = push
        p = rnd.uniform(lo, hi) * (1.25 if math.sin(a) > 0.3 else 1.0)
        tilt = euler(rnd.uniform(-16, 8) * (1 if math.sin(a) > 0 else -1), rnd.uniform(-12, 12), rnd.uniform(-10, 10))
        M = Matrix.Translation((cx, 0.25 - p, cz)) @ tilt
        out.append(stone(name, M, (sx, 1.0, sz), rnd))
    return out


def fallen(x, y, rnd, big=True):
    """A block or spall lying at the foot of the wall, half sunk into the litter."""
    if big:
        name = rnd.choice(("wall_a", "wall_b", "wall_c", "wall_d"))
        s = rnd.uniform(0.7, 0.95)
        h = 0.31 * s
    else:
        name = rnd.choice(("spall_a", "spall_b"))
        s = rnd.uniform(0.8, 1.3)
        h = 0.13 * s
    M = Matrix.Translation((x, y, h * 0.32)) @ euler(rnd.uniform(-14, 14), rnd.uniform(-14, 14), rnd.uniform(0, 360))
    return stone(name, M, (s, s, s), rnd)


def heaved_slabs(x, y, along, rnd, count=2):
    """Paving slabs a root lifted on its way under the floor: one edge up, cracked apart."""
    out = []
    ang = math.degrees(math.atan2(along.y, along.x))
    for k in range(count):
        off = Vector((along.y, -along.x, 0)) * ((k - (count - 1) * 0.5) * 0.6)
        lift = rnd.uniform(10, 24) * (1 if k % 2 == 0 else -1)
        M = Matrix.Translation((x + off.x, y + off.y, 0.0)) @ euler(lift, rnd.uniform(-6, 6), ang + 90 + rnd.uniform(-12, 12))
        out.append(stone("slab", M, (rnd.uniform(0.9, 1.15), 1.0, 1.0), rnd))
    return out


# ---------------------------------------------------------------- gap and earth

def gap_patch(gap, gw, gh, rnd):
    """The dark hole in the masonry: an irregular disc just in front of the face."""
    gx, gz = gap
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    seg = 22
    off = rnd.uniform(0, 50)
    centre = bm.verts.new((gx, -0.006, gz))
    rings = []
    for k in (0.5, 1.0):
        ring = []
        for j in range(seg):
            a = TAU * j / seg
            s = 1.0 + 0.28 * noise.noise(Vector((math.cos(a) * 1.6 + off, math.sin(a) * 1.6, 0.0)))
            ring.append(bm.verts.new((gx + math.cos(a) * gw * 0.5 * s * k, -0.012, gz + math.sin(a) * gh * 0.5 * s * k)))
        rings.append(ring)
    faces = []
    for j in range(seg):
        j1 = (j + 1) % seg
        faces.append(bm.faces.new((centre, rings[0][j], rings[0][j1])))
        faces.append(bm.faces.new((rings[0][j], rings[1][j], rings[1][j1], rings[0][j1])))
    for f in faces:
        f.material_index = GAP
        for lp in f.loops:
            lp[uv].uv = (lp.vert.co.x * 0.8, lp.vert.co.z * 0.8)
    me = bpy.data.meshes.new("gap")
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("gap", me)
    bpy.context.scene.collection.objects.link(ob)
    ob["block"] = 0.5
    ob["mat"] = GAP
    return ob


def earth(x, y, rx, ry, h, rnd):
    """Black earth pushed up where a root goes under the floor."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=1.0)
    off = Vector((rnd.uniform(0, 40), 0, 0))
    for v in bm.verts:
        c = v.co
        k = 1.0 + 0.25 * noise.noise(c * 2.2 + off)
        v.co = Vector((x + c.x * rx * k, y + c.y * ry * k, c.z * h * k - h * 0.62))
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        f.material_index = GAP
        f.smooth = True
        for lp in f.loops:
            lp[uv].uv = (lp.vert.co.x, lp.vert.co.y)
    me = bpy.data.meshes.new("earth")
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("earth", me)
    bpy.context.scene.collection.objects.link(ob)
    ob["block"] = 0.5
    ob["mat"] = GAP
    return ob


# ---------------------------------------------------------------- pieces

def piece(name, seed, gap, gw, gh, roots, frame, foot=3, spalls=4, mass=False, arches=0, lets=6, budget=8000):
    """roots: list of (r0, dx, reach, forks on face, forks on floor)."""
    rnd = random.Random(seed)
    w = Wood(seed)
    dives = []
    # The burl the roots spring from, swelling out of the gap.
    gx, gz = gap
    burl = max(r[0] for r in roots) * 1.2
    w.tube([V(gx, 0.3, gz), V(gx, -0.02, gz + 0.02), V(gx + 0.04, -burl * 0.75, gz - 0.06), V(gx + 0.02, -burl * 0.8, gz - burl * 0.9)],
           lambda t: burl * (1.0 - 0.35 * t), sides=14, step=0.05, knots=3, ridges=0.2)
    for r0, dx, reach, ff, gf in roots:
        P, rad, _ = main_root(w, gap, r0, dx, reach, rnd, sides=12 if r0 > 0.3 else 10, step=0.08 if r0 < 0.3 else 0.1)
        dives.append((P[-2], (P[-1] - P[-3]).normalized(), r0))
        for _ in range(ff):
            face_fork(w, P, rad, rnd.uniform(0.2, 0.55), rnd, reach_floor=rnd.random() < 0.5)
        for _ in range(gf):
            floor_fork(w, P, rad, rnd)
        for _ in range(rnd.randint(1, 2)):
            i = rnd.randint(3, max(4, len(P) // 2))
            if P[i].z > 0.7:
                rootlet(w, (P[i].x, P[i].y, P[i].z), rnd.uniform(0.3, 0.8), rnd.uniform(0.012, 0.022), rnd)
    gx, gz = gap
    for _ in range(lets):
        a = rnd.uniform(math.pi * 1.1, math.pi * 1.9)
        start = (gx + math.cos(a) * gw * 0.42, -0.01, gz + math.sin(a) * gh * 0.42)
        if start[2] > 0.5:
            rootlet(w, start, min(start[2] - 0.15, rnd.uniform(0.35, 1.1)), rnd.uniform(0.012, 0.03), rnd)
    for _ in range(arches):
        arch(w, rnd.uniform(-1.4, 1.4), -rnd.uniform(0.5, 1.6 if not mass else 2.6), rnd.uniform(0.07, 0.13) * (1.8 if mass else 1.0),
             rnd.uniform(0.7, 1.4), rnd, along=rnd.random() < 0.6)
    objs = [w.obj(name + "_wood")]
    objs.append(gap_patch(gap, gw, gh, rnd))
    objs += breach_frame(gap, gw, gh, rnd, frame)
    for k in range(foot):
        objs.append(fallen(gx + rnd.uniform(-0.9, 0.9) * (gw + 0.4), -rnd.uniform(0.3, 0.8), rnd, True))
    for k in range(spalls):
        objs.append(fallen(gx + rnd.uniform(-1.2, 1.2) * (gw + 0.3), -rnd.uniform(0.15, 1.1), rnd, False))
    for p, along, r0 in dives:
        along2 = Vector((along.x, along.y, 0))
        along2 = along2.normalized() if along2.length > 1e-4 else Vector((0, -1, 0))
        objs += heaved_slabs(p.x - along2.x * 0.15, p.y - along2.y * 0.15, along2, rnd, 2 if rnd.random() < 0.6 else 1)
        objs.append(earth(p.x + along2.x * 0.1, p.y + along2.y * 0.1, r0 * 1.15 + 0.04, r0 * 1.0 + 0.04, r0 * 0.25 + 0.02, rnd))
    if mass:
        # The heap of earth and broken masonry the mass pushed out round its foot.
        objs.append(earth(gx, -0.6, gw * 0.6, 0.6, 0.16, rnd))
    return finish(objs, name, budget)


def finish(objs, name, budget):
    for o in objs:
        me = o.data
        attr = me.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
        a = float(o.get("block", 0.5))
        for d in attr.data:
            d.color = (1.0, 0.5, 0.55, a)
        me.materials.clear()
        for m in MATS:
            me.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
        if "mat" in o:
            for p in me.polygons:
                p.material_index = int(o["mat"])
    select_only(objs)
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name + "_LOD0"
    ob.data.name = ob.name
    decimate(ob, budget)
    ob.data.set_sharp_from_angle(angle=math.radians(50))
    occlusion(ob)
    lods = [ob]
    for level, share in ((1, 0.32), (2, 0.1)):
        low = ob.copy()
        low.data = ob.data.copy()
        low.name = f"{name}_LOD{level}"
        low.data.name = low.name
        bpy.context.scene.collection.objects.link(low)
        decimate(low, max(200, int(triangles(ob) * share)))
        lods.append(low)
    return lods


def occlusion(ob, rays=14, reach=0.2):
    """r of the vertex colour: ambient occlusion from the whole piece (blocks shade blocks,
    roots shade the stone under them); g: convexity. b and a stay."""
    me = ob.data
    tree = BVHTree.FromObject(ob, bpy.context.evaluated_depsgraph_get())
    rnd = random.Random(5)
    dirs = []
    for _ in range(rays):
        u, v = rnd.random(), rnd.random()
        r = math.sqrt(u)
        dirs.append(Vector((r * math.cos(TAU * v), r * math.sin(TAU * v), math.sqrt(max(0.0, 1 - u)))))
    nb = [[] for _ in me.vertices]
    for e in me.edges:
        a, b = e.vertices
        nb[a].append(b)
        nb[b].append(a)
    attr = me.color_attributes["Col"]
    for v in me.vertices:
        n = v.normal
        rot = Vector((0, 0, 1)).rotation_difference(n)
        o = v.co + n * 0.004
        hits = sum(1 for d in dirs if tree.ray_cast(o, rot @ d, reach)[0] is not None)
        # The floor and the wall shade too.
        floor = min(1.0, max(0.0, 1.0 - v.co.z / 0.25)) * 0.35
        wall = min(1.0, max(0.0, 1.0 - (-v.co.y) / 0.3)) * 0.25
        # Kept gentle: the shader darkens the crevices further and grows moss in them.
        ao = 0.2 + 0.8 * max(0.0, (1.0 - hits / rays) * (1.0 - floor) * (1.0 - wall))
        conv = 0.0
        if nb[v.index]:
            avg = sum((me.vertices[i].co for i in nb[v.index]), Vector()) / len(nb[v.index])
            spread = sum((me.vertices[i].co - v.co).length for i in nb[v.index]) / len(nb[v.index])
            conv = -(avg - v.co).dot(n) / max(spread, 1e-4)
        c = attr.data[v.index].color
        attr.data[v.index].color = (ao, max(0.0, min(1.0, 0.5 + conv * 1.6)), c[2], c[3])
    me.update()


# Five pieces. Gap centre (x, z), gap width and height, then the roots:
# (radius at the wall, sideways run, reach over the floor, forks on the face, forks on the floor).
PIECES = {
    # A breach at chest height, two roots down the face and over the floor.
    "narrow": dict(seed=11, gap=(0.05, 1.35), gw=0.85, gh=0.66, frame=9, foot=2, spalls=4, arches=0, lets=6,
                   roots=[(0.20, -0.35, 1.0, 2, 1), (0.15, 0.42, 0.8, 1, 1), (0.11, 0.07, 0.65, 1, 0)]),
    # A wide breach higher up, three roots fanning out, one crossing the face.
    "wide": dict(seed=23, gap=(-0.1, 2.0), gw=1.25, gh=0.9, frame=11, foot=3, spalls=5, arches=1, lets=8,
                 roots=[(0.27, -0.63, 1.25, 2, 1), (0.22, 0.28, 1.1, 2, 1), (0.16, 0.91, 0.9, 1, 0)]),
    # A breach at the foot: two thick roots burst out level with the floor and heave it.
    "low": dict(seed=37, gap=(0.00, 0.5), gw=1.2, gh=0.62, frame=9, foot=2, spalls=5, arches=1, lets=2,
                roots=[(0.27, -0.42, 1.45, 0, 2), (0.20, 0.49, 1.25, 0, 1)]),
    # High up, roots hanging the whole height of the face in a curtain of rootlets.
    "high": dict(seed=41, gap=(0.1, 3.1), gw=1.0, gh=0.78, frame=10, foot=3, spalls=4, arches=0, lets=12,
                 roots=[(0.22, -0.28, 0.95, 3, 1), (0.18, 0.39, 0.85, 2, 0), (0.12, -0.77, 0.7, 1, 0)]),
    # The great mass of a chamber: a torn wall, five trunk-thick roots spreading far.
    "mass": dict(seed=53, gap=(0.00, 1.7), gw=2.2, gh=1.6, frame=18, foot=5, spalls=8, mass=True, budget=16000, arches=3, lets=8,
                 roots=[(0.54, -1.28, 2.6, 2, 2), (0.46, 1.12, 2.9, 2, 2), (0.41, -0.32, 2.2, 1, 1), (0.35, 0.40, 3.0, 1, 2),
                        (0.30, 1.30, 1.6, 1, 1)]),
}


def export_fbx(objs, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    select_only(objs)
    # Written beside the target and moved over it: Windows now and then refuses to truncate
    # the old file in place ("Invalid argument").
    # The dot keeps Unity from importing the half-written file.
    temp = os.path.join(os.path.dirname(path), "." + os.path.basename(path)[:-4] + ".part.fbx")
    bpy.ops.export_scene.fbx(filepath=temp, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", use_mesh_modifiers=True, use_tspace=False,
                             colors_type="LINEAR", path_mode="RELATIVE", add_leaf_bones=False, bake_anim=False)
    os.replace(temp, path)


def preview_materials():
    def tex(m, kind, data):
        n = m.node_tree.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(os.path.join(TEX, f"bark_willow_02_{kind}_1k.jpg"), check_existing=True)
        if data:
            n.image.colorspace_settings.name = "Non-Color"
        return n
    m = bpy.data.materials[MATS[0]]
    m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    m.node_tree.links.new(tex(m, "diff", False).outputs["Color"], bsdf.inputs["Base Color"])
    nm = m.node_tree.nodes.new("ShaderNodeNormalMap")
    m.node_tree.links.new(tex(m, "nor_gl", True).outputs["Color"], nm.inputs["Color"])
    m.node_tree.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    for name, col in ((MATS[1], (0.32, 0.3, 0.27, 1)), (MATS[2], (0.02, 0.018, 0.015, 1))):
        mm = bpy.data.materials[name]
        mm.use_nodes = True
        mm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = col
    # The wall behind.
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0.01, 2.5), rotation=(math.radians(90), 0, 0))
    wall = bpy.context.active_object
    wall.scale = (7, 5, 1)
    wm = bpy.data.materials.new("wall")
    wm.use_nodes = True
    wm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.38, 0.36, 0.33, 1)
    wall.data.materials.append(wm)
    return wall


def build():
    reset()
    only = [a.split("=", 1)[1] for a in args() if a.startswith("only=")]
    folder = os.path.join(PROPS, "wall_roots")
    made = []
    for key, spec in PIECES.items():
        if only and key not in only:
            continue
        lods = piece("roots_" + key, **spec)
        export_fbx(lods, os.path.join(folder, f"roots_{key}.fbx"))
        d = dims(lods[0])
        print(f"PIECE roots_{key}: LOD0 {triangles(lods[0])} / LOD1 {triangles(lods[1])} / LOD2 {triangles(lods[2])} tris, "
              f"dims {tuple(round(x, 2) for x in d)}")
        made.append(lods)
    if "preview" in args():
        wall = preview_materials()
        for lods in made:
            for o in bpy.context.scene.objects:
                if o.name.startswith(("roots_", "lib_")):
                    o.hide_render = o is not lods[0]
            preview([lods[0]], lods[0].name.replace("_LOD0", ""), view=(0.55, -1.0, 0.45), lens=35, samples=20)


build()
