"""The raven of the labyrinth, modelled from code (Blender 5.1, run headless).

Usage: blender -b --factory-startup --python-exit-code 1 -P raven.py [-- --render-only]

Writes to Assets/_Project/Models/Wildlife/raven/:
  raven_perched.fbx      sitting, wings folded, feet at the origin, about 650 triangles
  raven_perched_lod.fbx  the same, about 230 triangles
  raven_flight.fbx       wings spread, legs tucked, body centre at the origin, about 650 triangles
  raven_flight_lod.fbx   the same, about 230 triangles
  T_Raven.png            512 px atlas: RGB albedo (sRGB), A gloss
and a control render to the scratch folder (raven_control.png).

No skeleton. Everything that moves is marked in the vertex colour, and the shader
(Shaders/Wildlife/LabyrinthRaven.shader) moves it:
  r  wing: 1 on the spread wings (they flap about the body's long axis; the shoulder is at
     |x| = SHOULDER_X, the wrist at |x| = WRIST_X, both in metres in the model) and on the
     folded wings of the perched bird (a small shrug)
  g  head: 1 on the head and beak, fading down the neck; it turns about a vertical axis
     through HEAD_PIVOT (perched) or nods (flight)
  b  tail: 1 on the tail; it bobs about the rump
The model is built in Unity's frame (x right, y up, z forward, metres) and converted on
export: Blender -Y is Unity +Z, as for the props (Tools/blender/props/proplib.py).
The texture is painted by this script: rows of overlapping body feathers, the long flight
feathers on the wings and tail, a horn-grey beak and legs; the alpha holds the gloss that the
shader turns into the raven's blue-violet sheen.
"""
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Project", "Models", "Wildlife", "raven")
SCRATCH = os.environ.get("RAVEN_SCRATCH", os.path.join(tempfile.gettempdir(), "labyrinth_raven"))

SHOULDER_X = 0.045
WRIST_X = 0.28
HEAD_PIVOT = (0.0, 0.29, 0.075)
TEX = 512

# UV regions of the atlas (u0, v0, u1, v1)
UV_BODY = (0.0, 0.0, 0.5, 1.0)
UV_WING = (0.5, 0.0, 1.0, 0.5)
UV_TAIL = (0.5, 0.5, 1.0, 0.75)
UV_HORN = (0.75, 0.75, 1.0, 1.0)
UV_FOOT = (0.5, 0.75, 0.75, 1.0)


def lerp(a, b, t):
    return a + (b - a) * t


def smooth(e0, e1, x):
    t = min(1.0, max(0.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def region(r, u, v):
    return (lerp(r[0], r[2], u), lerp(r[1], r[3], v))


class Builder:
    """Vertices in Unity's frame with a colour each; faces with a UV per corner."""

    def __init__(self):
        self.verts = []
        self.colors = []
        self.faces = []

    def vert(self, p, color=(0, 0, 0)):
        self.verts.append(Vector(p))
        self.colors.append(tuple(color) + (1.0,))
        return len(self.verts) - 1

    def face(self, idx, uvs):
        self.faces.append((tuple(idx), tuple(uvs)))

    def quad(self, a, b, c, d, ua, ub, uc, ud):
        self.face((a, b, c, d), (ua, ub, uc, ud))

    def tri(self, a, b, c, ua, ub, uc):
        self.face((a, b, c), (ua, ub, uc))

    def triangles(self):
        return sum(len(f[0]) - 2 for f in self.faces)

    def to_object(self, name):
        mesh = bpy.data.meshes.new(name)
        # Unity (x, y, z) -> Blender (x, -z, y): Blender -Y exports as Unity +Z.
        mesh.from_pydata([(v.x, -v.z, v.y) for v in self.verts], [], [f[0] for f in self.faces])
        uv = mesh.uv_layers.new(name="UVMap")
        col = mesh.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
        for poly, (idx, uvs) in zip(mesh.polygons, self.faces):
            for k, li in enumerate(range(poly.loop_start, poly.loop_start + poly.loop_total)):
                uv.data[li].uv = uvs[k]
                col.data[li].color = self.colors[idx[k]]
        mesh.validate()
        mesh.update()
        for p in mesh.polygons:
            p.use_smooth = True
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


# ------------------------------------------------------------------ body

def frame(points, i):
    a = points[max(0, i - 1)]
    b = points[min(len(points) - 1, i + 1)]
    t = (b - a).normalized()
    x = Vector((1, 0, 0))
    up = t.cross(x).normalized()
    return t, x, up


def loft(b, sections, ring, uv_rect, v_range, color_fn, keel=1.12, close_back=True, close_front=True,
         profile=None):
    """A tube through sections (z, y, rx, ry) along a spine in the x = 0 plane, seam under the belly."""
    centres = [Vector((0.0, s[1], s[0])) for s in sections]
    lengths = [0.0]
    for i in range(1, len(centres)):
        lengths.append(lengths[-1] + (centres[i] - centres[i - 1]).length)
    total = lengths[-1]
    rings = []
    for i, s in enumerate(sections):
        _, x, up = frame(centres, i)
        idx = []
        for k in range(ring):
            a = -math.pi / 2 + 2 * math.pi * k / ring
            c, sn = math.cos(a), math.sin(a)
            rx, ry = s[2], s[3]
            if profile:
                rx, ry = profile(i, a, rx, ry)
            if sn < 0:
                ry *= keel
            p = centres[i] + x * (rx * c) + up * (ry * sn)
            idx.append(b.vert(p, color_fn(i, p)))
        rings.append(idx)

    def uv_of(i, k):
        v = lerp(v_range[0], v_range[1], lengths[i] / total)
        return region(uv_rect, k / ring, v)

    for i in range(len(rings) - 1):
        for k in range(ring):
            k2 = k + 1
            a, bb = rings[i][k], rings[i][k2 % ring]
            c, d = rings[i + 1][k2 % ring], rings[i + 1][k]
            b.quad(a, bb, c, d, uv_of(i, k), uv_of(i, k2), uv_of(i + 1, k2), uv_of(i + 1, k))

    def cap(i, tip, inward):
        centre = b.vert(tip, color_fn(i, tip))
        cu = uv_of(i, ring // 2)
        for k in range(ring):
            k2 = (k + 1) % ring
            if inward:
                b.tri(rings[i][k2], rings[i][k], centre, uv_of(i, k + 1), uv_of(i, k), cu)
            else:
                b.tri(rings[i][k], rings[i][k2], centre, uv_of(i, k), uv_of(i, k + 1), cu)

    if close_back:
        t, _, _ = frame(centres, 0)
        cap(0, centres[0] - t * sections[0][2] * 0.6, True)
    if close_front:
        t, _, _ = frame(centres, len(centres) - 1)
        cap(len(centres) - 1, centres[-1] + t * sections[-1][2] * 0.5, False)
    return rings, centres


def beak(b, sections, tip, ring, color):
    """The heavy beak: a short loft ending in a point, the culmen curving down."""
    centres = [Vector((0.0, s[1], s[0])) for s in sections] + [Vector((0.0, tip[1], tip[0]))]
    rings = []
    for i, s in enumerate(sections):
        _, x, up = frame(centres, i)
        idx = []
        for k in range(ring):
            a = -math.pi / 2 + 2 * math.pi * k / ring
            c, sn = math.cos(a), math.sin(a)
            # A deep, narrow bill: the ridge on top, a flatter underside.
            ry = s[3] * (1.0 if sn > 0 else 0.8)
            p = centres[i] + x * (s[2] * c) + up * (ry * sn)
            idx.append(b.vert(p, color))
        rings.append(idx)
    t_uv = lambda i, k: region(UV_HORN, k / ring, i / len(sections))
    for i in range(len(rings) - 1):
        for k in range(ring):
            k2 = (k + 1) % ring
            b.quad(rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k],
                   t_uv(i, k), t_uv(i, k + 1), t_uv(i + 1, k + 1), t_uv(i + 1, k))
    tip_i = b.vert(centres[-1], color)
    last = rings[-1]
    for k in range(ring):
        k2 = (k + 1) % ring
        b.tri(last[k], last[k2], tip_i, t_uv(len(rings) - 1, k), t_uv(len(rings) - 1, k + 1), region(UV_HORN, 0.5, 1.0))


def subsample(sections, keep_every):
    if keep_every <= 1:
        return sections
    out = sections[::keep_every]
    if out[-1] is not sections[-1]:
        out.append(sections[-1])
    return out


# ------------------------------------------------------------------ tail

def tail(b, root, tip_dir, length, base_half, end_half, columns, rows, color, dome=0.010, droop=0.0):
    """A wedge-shaped tail sheet: the middle feathers longest, a feather tip at every column."""
    root = Vector(root)
    d = Vector(tip_dir).normalized()
    side = Vector((1, 0, 0))
    up = d.cross(side).normalized() * -1.0
    if up.y < 0:
        up = -up
    half_cols = (columns - 1) / 2.0
    grid = []
    for r in range(rows + 1):
        t = r / rows
        row = []
        for c in range(columns):
            s = (c - half_cols) / half_cols  # -1..1
            reach = length * (1.0 - 0.16 * abs(s))  # wedge: the centre feathers are the longest
            along = reach * t
            half = lerp(base_half, end_half, t ** 0.8)
            p = root + d * along + side * (s * half) + up * (dome * (1 - s * s) * (0.4 + 0.6 * t)) - up * (droop * t * t)
            row.append(b.vert(p, color))
        grid.append(row)
    uv = lambda r, c: region(UV_TAIL, c / (columns - 1), r / rows)
    for r in range(rows):
        for c in range(columns - 1):
            b.quad(grid[r][c], grid[r][c + 1], grid[r + 1][c + 1], grid[r + 1][c], uv(r, c), uv(r, c + 1), uv(r + 1, c + 1), uv(r + 1, c))
    # Ragged end: a short feather tip between every two columns.
    for c in range(columns - 1):
        a, bb = grid[rows][c], grid[rows][c + 1]
        pa, pb = b.verts[a], b.verts[bb]
        mid = (pa + pb) * 0.5 + d * (length * 0.045)
        m = b.vert(mid, color)
        b.tri(a, bb, m, uv(rows, c), uv(rows, c + 1), region(UV_TAIL, (c + 0.5) / (columns - 1), 1.0))


# ------------------------------------------------------------------ spread wing

def spread_wing(b, sign, lod):
    """One spread wing, x > 0 for sign = 1: a cambered sheet of the arm and hand, the trailing
    edge of the secondaries ragged, and the five separated primaries ("fingers") of a raven."""
    stations = [0.045, 0.10, 0.16, 0.22, 0.28, 0.33, 0.38, 0.42] if not lod else [0.045, 0.13, 0.22, 0.30, 0.42]
    chords = [0.0, 0.16, 0.45, 1.0] if not lod else [0.0, 0.3, 1.0]
    span_uv = 0.64

    def leading(x):
        if x <= WRIST_X:
            return lerp(0.050, 0.085, smooth(0.045, WRIST_X, x))
        return lerp(0.085, 0.045, (x - WRIST_X) / (0.42 - WRIST_X))

    def trailing(x):
        if x <= WRIST_X:
            return lerp(-0.120, -0.150, smooth(0.045, 0.16, x))
        return lerp(-0.150, -0.110, (x - WRIST_X) / (0.42 - WRIST_X))

    def point(x, f):
        z = lerp(leading(x), trailing(x), f)
        # Camber: the leading edge is thick and high, the feathers sag behind it.
        y = 0.022 * math.sin(math.pi * min(1.0, f * 1.6)) * (1 - 0.5 * x / 0.42) - 0.004 * f
        y += (x - SHOULDER_X) * 0.07  # a slight dihedral
        return Vector((sign * x, y, z))

    def uv(x, f):
        z = lerp(leading(x), trailing(x), f)
        return region(UV_WING, x / span_uv, (0.10 - z) / 0.30)

    grid = [[b.vert(point(x, f), (1, 0, 0)) for f in chords] for x in stations]
    for i in range(len(stations) - 1):
        for j in range(len(chords) - 1):
            a, bb, c, d = grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]
            ua, ub, uc, ud = uv(stations[i], chords[j]), uv(stations[i + 1], chords[j]), uv(stations[i + 1], chords[j + 1]), uv(stations[i], chords[j + 1])
            if sign > 0:
                b.quad(a, d, c, bb, ua, ud, uc, ub)
            else:
                b.quad(a, bb, c, d, ua, ub, uc, ud)
    if not lod:
        # Ragged trailing edge of the secondaries.
        for i in range(len(stations) - 2):
            x0, x1 = stations[i], stations[i + 1]
            xm = (x0 + x1) * 0.5
            tip = point(xm, 1.0) + Vector((0, -0.002, -0.016))
            m = b.vert(tip, (1, 0, 0))
            b.tri(grid[i][-1], grid[i + 1][-1], m, uv(x0, 1.0), uv(x1, 1.0), uv(xm, 1.08))

    # The fingers: five long primaries fanning out from the tip of the hand.
    fingers = 5 if not lod else 3
    lengths = [0.135, 0.150, 0.155, 0.140, 0.120] if not lod else [0.15, 0.16, 0.13]
    segs = 3 if not lod else 1
    for j in range(fingers):
        f = j / (fingers - 1)
        base_x = 0.39 - 0.04 * f
        base = point(base_x, lerp(0.10, 0.92, f))
        d = Vector((1.0, 0.0, lerp(0.12, -0.42, f))).normalized()
        d.x *= sign
        across = Vector((0, 1, 0)).cross(d).normalized()
        length = lengths[j]
        w0 = 0.058 if not lod else 0.08
        prev = None
        for s in range(segs + 1):
            t = s / segs
            c = base + d * (length * t * 0.88) + Vector((0, 0.018 * t * t, 0))
            w = w0 * (1 - 0.45 * t)
            l = b.vert(c - across * w * 0.5, (1, 0, 0))
            r = b.vert(c + across * w * 0.5, (1, 0, 0))
            ux = (base_x + length * t * 0.88) / span_uv
            ul = region(UV_WING, min(0.999, ux), 0.70 + 0.12 * j / fingers)
            ur = region(UV_WING, min(0.999, ux), 0.70 + 0.12 * (j + 0.8) / fingers)
            if prev:
                b.quad(prev[0], prev[1], r, l, prev[2], prev[3], ur, ul)
            prev = (l, r, ul, ur)
        tip = b.vert(base + d * length + Vector((0, 0.020, 0)), (1, 0, 0))
        b.tri(prev[0], prev[1], tip, prev[2], prev[3], region(UV_WING, min(0.999, (base_x + length) / span_uv), 0.70 + 0.12 * (j + 0.4) / fingers))


# ------------------------------------------------------------------ folded wing (perched)

def body_at(sections, z):
    """Centre y, rx, ry of a perched body at z (clamped beyond its ends)."""
    zs = [s[0] for s in sections]
    if z <= zs[0]:
        s = sections[0]
        k = (zs[0] - z) / 0.2
        return s[1] - 0.45 * (zs[0] - z), max(0.012, s[2] * (1 - k)), max(0.010, s[3] * (1 - k))
    for i in range(len(zs) - 1):
        if zs[i] <= z <= zs[i + 1]:
            t = (z - zs[i]) / (zs[i + 1] - zs[i])
            a, c = sections[i], sections[i + 1]
            return lerp(a[1], c[1], t), lerp(a[2], c[2], t), lerp(a[3], c[3], t)
    s = sections[-1]
    return s[1], s[2], s[3]


def folded_wing(b, sign, sections, lod):
    """A folded wing lying along the side and back, its primaries crossing over the tail."""
    along = 7 if not lod else 4
    across = [0.0, 0.45, 1.0] if not lod else [0.0, 1.0]
    z0, z1 = 0.035, -0.27
    grid = []
    for i in range(along):
        t = i / (along - 1)
        z = lerp(z0, z1, t)
        cy, rx, ry = body_at(sections, z)
        width = smooth(0.0, 0.22, t) * (1 - smooth(0.55, 1.0, t) * 0.85)
        row = []
        for f in across:
            # From high on the back (f = 0) down the flank (f = 1).
            ang = lerp(math.radians(80), math.radians(80) - math.radians(105) * width, f)
            r_out = 0.010 + 0.004 * (1 - t)
            x = (rx + r_out) * math.cos(ang)
            y = cy + (ry + r_out) * math.sin(ang)
            if t > 0.62:
                # Past the rump the tips lie on the tail, close to the middle.
                k = smooth(0.62, 1.0, t)
                x = lerp(x, 0.012 + 0.014 * f, k)
            row.append(b.vert(Vector((sign * x, y, z)), (1, 0, 0)))
        grid.append(row)
    uv = lambda i, j: region(UV_WING, 0.08 + 0.55 * (i / (along - 1)), 0.05 + 0.6 * across[j])
    for i in range(along - 1):
        for j in range(len(across) - 1):
            a, bb, c, d = grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]
            if sign > 0:
                b.quad(a, bb, c, d, uv(i, j), uv(i + 1, j), uv(i + 1, j + 1), uv(i, j + 1))
            else:
                b.quad(a, d, c, bb, uv(i, j), uv(i, j + 1), uv(i + 1, j + 1), uv(i + 1, j))
    # Pointed tip.
    last = grid[-1]
    tip_p = (b.verts[last[0]] + b.verts[last[-1]]) * 0.5 + Vector((0, -0.006, -0.05))
    tip = b.vert(tip_p, (1, 0, 0))
    for j in range(len(across) - 1):
        b.tri(last[j], last[j + 1], tip, uv(along - 1, j), uv(along - 1, j + 1), region(UV_WING, 0.66, 0.4))


# ------------------------------------------------------------------ legs

def leg(b, sign, lod):
    top = Vector((sign * 0.024, 0.078, -0.004))
    ankle = Vector((sign * 0.030, 0.018, 0.004))
    sides = 4 if not lod else 3
    r = 0.0052
    ring_top, ring_bot = [], []
    for k in range(sides):
        a = 2 * math.pi * k / sides
        off = Vector((math.cos(a) * r, 0, math.sin(a) * r))
        ring_top.append(b.vert(top + off * 1.6))
        ring_bot.append(b.vert(ankle + off))
    for k in range(sides):
        k2 = (k + 1) % sides
        uv = lambda u, v: region(UV_FOOT, u, v)
        b.quad(ring_top[k], ring_top[k2], ring_bot[k2], ring_bot[k], uv(k / sides, 1), uv((k + 1) / sides, 1), uv((k + 1) / sides, 0.4), uv(k / sides, 0.4))
    if lod:
        return
    # Three toes forward, one back: thin triangular prisms gripping the stone.
    toes = [(Vector((sign * 0.35, 0, 1)), 0.050), (Vector((0, 0, 1)), 0.056), (Vector((-sign * 0.35, 0, 1)), 0.046), (Vector((0, 0, -1)), 0.036)]
    for d, length in toes:
        d = d.normalized()
        side = Vector((0, 1, 0)).cross(d).normalized()
        base = ankle + Vector((0, -0.012, 0))
        tri0 = [b.vert(base + side * 0.0055 + Vector((0, -0.003, 0))), b.vert(base - side * 0.0055 + Vector((0, -0.003, 0))), b.vert(base + Vector((0, 0.005, 0)))]
        mid = base + d * length * 0.55 + Vector((0, -0.004, 0))
        tri1 = [b.vert(mid + side * 0.004 + Vector((0, -0.002, 0))), b.vert(mid - side * 0.004 + Vector((0, -0.002, 0))), b.vert(mid + Vector((0, 0.0035, 0)))]
        tip = b.vert(base + d * length + Vector((0, -0.010, 0)))
        uv = lambda u, v: region(UV_FOOT, u, v)
        for k in range(3):
            k2 = (k + 1) % 3
            b.quad(tri0[k], tri0[k2], tri1[k2], tri1[k], uv(k / 3, 0.35), uv((k + 1) / 3, 0.35), uv((k + 1) / 3, 0.15), uv(k / 3, 0.15))
            b.tri(tri1[k], tri1[k2], tip, uv(k / 3, 0.15), uv((k + 1) / 3, 0.15), uv(0.5, 0.02))


def hackles(b, centre, rx, ry):
    """The shaggy throat of a raven: a beard of pointed feathers under the neck."""
    for k in range(7):
        s = (k - 3) / 3.0
        base = centre + Vector((s * rx * 0.75, -ry * 0.75, 0.004))
        tip = base + Vector((s * 0.006, -0.026 - 0.008 * (1 - abs(s)), 0.010))
        w = Vector((0.0065, 0, 0))
        g = (0, 0.25, 0)
        a = b.vert(base - w, g)
        c = b.vert(base + w, g)
        t = b.vert(tip, g)
        b.tri(a, c, t, region(UV_BODY, 0.45, 0.78), region(UV_BODY, 0.55, 0.78), region(UV_BODY, 0.5, 0.74))


# ------------------------------------------------------------------ the two birds

PERCHED = [
    (-0.150, 0.100, 0.024, 0.020),
    (-0.120, 0.115, 0.044, 0.036),
    (-0.085, 0.135, 0.061, 0.054),
    (-0.045, 0.155, 0.072, 0.067),
    (-0.005, 0.180, 0.075, 0.073),
    (0.030, 0.208, 0.069, 0.069),
    (0.055, 0.240, 0.060, 0.061),
    (0.070, 0.270, 0.050, 0.052),
    (0.080, 0.295, 0.044, 0.046),
    (0.095, 0.315, 0.041, 0.041),
    (0.120, 0.328, 0.037, 0.035),
    (0.145, 0.330, 0.030, 0.028),
    (0.160, 0.328, 0.021, 0.021),
]
PERCHED_BEAK = ([(0.154, 0.325, 0.0165, 0.020), (0.186, 0.321, 0.0120, 0.0145), (0.212, 0.315, 0.0065, 0.0075)], (0.229, 0.305))

FLIGHT = [
    (-0.160, 0.004, 0.024, 0.018),
    (-0.130, 0.004, 0.045, 0.035),
    (-0.090, 0.000, 0.060, 0.050),
    (-0.040, 0.000, 0.070, 0.060),
    (0.010, 0.000, 0.072, 0.064),
    (0.050, 0.002, 0.065, 0.059),
    (0.090, 0.008, 0.050, 0.050),
    (0.120, 0.014, 0.041, 0.042),
    (0.145, 0.018, 0.037, 0.038),
    (0.170, 0.022, 0.038, 0.037),
    (0.200, 0.024, 0.035, 0.033),
    (0.225, 0.022, 0.027, 0.025),
    (0.240, 0.020, 0.020, 0.020),
]
FLIGHT_BEAK = ([(0.234, 0.017, 0.016, 0.019), (0.266, 0.013, 0.012, 0.014), (0.290, 0.008, 0.0065, 0.0075)], (0.307, 0.001))


def head_weight(sections, first_head):
    def fn(i, p):
        g = 1.0 if i >= first_head else (0.55 if i == first_head - 1 else (0.15 if i == first_head - 2 else 0.0))
        return (0, g, 0)
    return fn


def perched(lod):
    b = Builder()
    sections = PERCHED if not lod else subsample(PERCHED, 2)
    first_head = 9 if not lod else 5
    ring = 14 if not lod else 10
    loft(b, sections, ring, UV_BODY, (0.02, 0.86), head_weight(sections, first_head))
    bs, tip = PERCHED_BEAK
    beak(b, bs if not lod else [bs[0], bs[2]], tip, 8 if not lod else 4, (0, 1, 0))
    folded_wing(b, 1, PERCHED, lod)
    folded_wing(b, -1, PERCHED, lod)
    tail(b, (0.0, 0.112, -0.125), (0.0, -0.40, -1.0), 0.215, 0.030, 0.052, 7 if not lod else 3, 2 if not lod else 1, (0, 0, 1))
    leg(b, 1, lod)
    leg(b, -1, lod)
    if not lod:
        c = Vector((0.0, PERCHED[7][1], PERCHED[7][0]))
        hackles(b, c, PERCHED[7][2], PERCHED[7][3])
    return b


def flight(lod):
    b = Builder()
    sections = FLIGHT if not lod else subsample(FLIGHT, 2)
    first_head = 9 if not lod else 5
    ring = 14 if not lod else 10
    loft(b, sections, ring, UV_BODY, (0.02, 0.86), head_weight(sections, first_head))
    bs, tip = FLIGHT_BEAK
    beak(b, bs if not lod else [bs[0], bs[2]], tip, 8 if not lod else 4, (0, 1, 0))
    spread_wing(b, 1, lod)
    spread_wing(b, -1, lod)
    tail(b, (0.0, 0.002, -0.140), (0.0, -0.03, -1.0), 0.225, 0.030, 0.078, 7 if not lod else 3, 2 if not lod else 1, (0, 0, 1), dome=0.006)
    return b


# ------------------------------------------------------------------ texture

def paint_texture(path):
    rng = np.random.default_rng(7)
    h = w = TEX
    v, u = np.mgrid[0:h, 0:w].astype(np.float32)
    u = (u + 0.5) / w
    v = (v + 0.5) / h
    albedo = np.full((h, w), 0.12, np.float32)
    gloss = np.full((h, w), 0.55, np.float32)

    def noise(scale, seed):
        g = np.random.default_rng(seed).random((scale + 1, scale + 1)).astype(np.float32)
        x = u * scale
        y = v * scale
        x0 = np.floor(x).astype(int) % scale
        y0 = np.floor(y).astype(int) % scale
        fx = x - np.floor(x)
        fy = y - np.floor(y)
        fx = fx * fx * (3 - 2 * fx)
        fy = fy * fy * (3 - 2 * fy)
        a = g[y0, x0] * (1 - fx) + g[y0, x0 + 1] * fx
        c = g[y0 + 1, x0] * (1 - fx) + g[y0 + 1, x0 + 1] * fx
        return a * (1 - fy) + c * fy

    n1 = noise(32, 1)
    n2 = noise(96, 2)

    # Body: rows of small overlapping feathers, tips toward the tail (v = 0).
    body = u < 0.5
    bu = u / 0.5
    rows = 46.0
    cols = 24.0
    ry = v * rows
    row = np.floor(ry)
    fy = ry - row
    cx = bu * cols + 0.5 * (row % 2)
    fx = cx - np.floor(cx)
    edge = fy - 0.55 * (fx - 0.5) ** 2 * 4  # rounded feather tip
    rim = np.exp(-((edge - 0.08) ** 2) / 0.004)
    shade = 0.105 + 0.045 * fy + 0.05 * rim + 0.02 * (n2 - 0.5)
    shadow = np.clip(1 - edge * 8, 0, 1) * 0.03
    albedo = np.where(body, shade - shadow, albedo)
    gloss = np.where(body, 0.50 + 0.22 * fy + 0.05 * n1 - 0.25 * shadow / 0.03 * 0.3, gloss)
    # The face around the beak and the throat beard are a touch duller.
    face = body & (v > 0.80)
    albedo = np.where(face, albedo * 0.92, albedo)

    # Wings: long flight feathers running back from the leading edge.
    wing = (u >= 0.5) & (v < 0.5)
    wu = (u - 0.5) / 0.5
    wv = v / 0.5
    feather = wu * 26.0
    ff = feather - np.floor(feather)
    shaft = np.exp(-((ff - 0.5) ** 2) / 0.0025)
    gap = np.exp(-(ff ** 2) / 0.004) + np.exp(-((ff - 1) ** 2) / 0.004)
    coverts = wv < 0.42
    cov_rows = wv * 30
    cf = cov_rows - np.floor(cov_rows)
    cov_edge = np.exp(-((cf - 0.15) ** 2) / 0.006)
    wing_shade = np.where(coverts, 0.11 + 0.04 * cov_edge + 0.02 * cf, 0.10 + 0.03 * shaft - 0.04 * gap + 0.015 * wv)
    wing_shade += 0.015 * (n2 - 0.5)
    albedo = np.where(wing, wing_shade, albedo)
    gloss = np.where(wing, np.where(coverts, 0.68 + 0.06 * cf, 0.58 + 0.10 * shaft - 0.20 * gap), gloss)

    # Tail: twelve feathers side by side.
    tailr = (u >= 0.5) & (v >= 0.5) & (v < 0.75)
    tu = (u - 0.5) / 0.5 * 12.0
    tf = tu - np.floor(tu)
    tshaft = np.exp(-((tf - 0.5) ** 2) / 0.003)
    tgap = np.exp(-(tf ** 2) / 0.006) + np.exp(-((tf - 1) ** 2) / 0.006)
    albedo = np.where(tailr, 0.10 + 0.025 * tshaft - 0.035 * tgap + 0.01 * (n2 - 0.5), albedo)
    gloss = np.where(tailr, 0.60 + 0.08 * tshaft - 0.2 * tgap, gloss)

    # Beak: dark horn, a little lighter along the ridge; legs: dull scaled grey-black.
    horn = (u >= 0.75) & (v >= 0.75)
    albedo = np.where(horn, 0.085 + 0.02 * n1, albedo)
    gloss = np.where(horn, 0.50 + 0.05 * n2, gloss)
    foot = (u >= 0.5) & (u < 0.75) & (v >= 0.75)
    scales = np.abs(np.sin(v * 900.0)) * 0.012
    albedo = np.where(foot, 0.075 + scales + 0.01 * n2, albedo)
    gloss = np.where(foot, 0.28, gloss)

    rgb = np.stack([albedo * 0.96, albedo * 0.98, albedo * 1.04], axis=-1)
    rgb = np.clip(rgb, 0, 1)
    rgba = np.concatenate([rgb, np.clip(gloss, 0, 1)[..., None]], axis=-1)
    img = bpy.data.images.new("T_Raven", w, h, alpha=True)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(rgba.astype(np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    return img


# ------------------------------------------------------------------ export and render

def export(obj, name):
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    path = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", use_mesh_modifiers=True, use_tspace=False,
                             colors_type="LINEAR", path_mode="STRIP", add_leaf_bones=False, bake_anim=False)
    return path


def material(img):
    m = bpy.data.materials.new("raven")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(tex.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
    bsdf.inputs["Coat Weight"].default_value = 0.35
    bsdf.inputs["Coat Tint"].default_value = (0.55, 0.65, 1.0, 1.0)
    return m


def render(objs, path):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 48
    sc.cycles.use_denoising = True
    sc.render.resolution_x = 960
    sc.render.resolution_y = 540
    sc.view_settings.view_transform = "AgX"
    world = bpy.data.worlds.new("sky")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.60, 0.66, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    sc.world = world
    cam_d = bpy.data.cameras.new("cam")
    cam_d.lens = 55
    cam = bpy.data.objects.new("cam", cam_d)
    sc.collection.objects.link(cam)
    target = Vector((0.0, 0.0, 0.25))
    cam.location = target + Vector((1.15, -1.55, 0.55))
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    sun_d = bpy.data.lights.new("sun", "SUN")
    sun_d.energy = 3.5
    sun = bpy.data.objects.new("sun", sun_d)
    sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(-35))
    sc.collection.objects.link(sun)
    # A slab of wall top for the perched bird.
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, -0.1))
    slab = bpy.context.active_object
    slab.scale = (0.6, 0.5, 0.2)
    sm = bpy.data.materials.new("stone")
    sm.use_nodes = True
    sm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.25, 0.25, 0.23, 1)
    slab.data.materials.append(sm)
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(SCRATCH, exist_ok=True)
    tex_path = os.path.join(OUT, "T_Raven.png")
    os.makedirs(OUT, exist_ok=True)
    img = paint_texture(tex_path)
    mat = material(img)
    report = []
    made = {}
    for name, fn, lod in (("raven_perched", perched, False), ("raven_perched_lod", perched, True),
                          ("raven_flight", flight, False), ("raven_flight_lod", flight, True)):
        b = fn(lod)
        obj = b.to_object(name)
        obj.data.materials.append(mat)
        export(obj, name)
        made[name] = obj
        dims = obj.dimensions
        report.append(f"{name}: {b.triangles()} tris, {len(b.verts)} verts, size {dims.x:.3f} x {dims.z:.3f} x {dims.y:.3f} m (w h l)")
    for line in report:
        print("RAVEN " + line)

    # Control render: the perched bird on a slab, a flying one above and behind it.
    for name, obj in made.items():
        obj.hide_render = name not in ("raven_perched", "raven_flight")
    fly = made["raven_flight"]
    fly.location = (-0.30, 0.35, 0.72)
    fly.rotation_euler = (math.radians(-30), math.radians(-25), math.radians(60))
    perch = made["raven_perched"]
    perch.rotation_euler = (0, 0, math.radians(-40))
    render(list(made.values()), os.path.join(SCRATCH, "raven_control.png"))
    print("RAVEN control render " + os.path.join(SCRATCH, "raven_control.png"))

    # Second control render: the flying bird alone, seen from below and to the side, as from the ground.
    perch.hide_render = True
    for obj in bpy.data.objects:
        if obj.name.startswith("Cube"):
            obj.hide_render = True
    fly.location = (0.0, 0.0, 0.25)
    fly.rotation_euler = (math.radians(8), math.radians(-14), math.radians(25))
    cam = bpy.context.scene.camera
    cam.location = Vector((0.55, -1.35, -0.55))
    cam.rotation_euler = (Vector((0.0, 0.0, 0.25)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.render.filepath = os.path.join(SCRATCH, "raven_control_flight.png")
    bpy.ops.render.render(write_still=True)
    print("RAVEN control render " + os.path.join(SCRATCH, "raven_control_flight.png"))


main()
