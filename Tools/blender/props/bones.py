"""Bones: a femur, a rib and a small scatter pile (one mesh of 8 bones dropped
on the floor). Femur from metaballs, decimated; rib swept along a curve.
Material: bone.

blender -b -P bones.py
"""
import os
import random
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from proplib import *  # noqa: E402,F403


def femur_obj(name, tris, length=1.0, thick=1.0, mirror=False):
    def s(p):
        return V(p[0] * length, p[1] * thick * (-1 if mirror else 1), p[2] * thick)
    els = [
        ball(s((0.212, 0.05, 0.02)), 0.0225 * thick),                                   # head
        capsule(s((0.168, 0.002, 0.0)), s((0.205, 0.043, 0.016)), 0.0135 * thick),       # neck, angled up and in
        ellipsoid(s((0.18, -0.02, 0.006)), 0.017 * thick, 1.5, 0.9, 1.15),               # greater trochanter
        ball(s((0.142, 0.014, -0.013)), 0.008 * thick),                                  # lesser trochanter
        capsule(s((0.16, -0.004, 0.0)), s((-0.155, 0.0, 0.002)), 0.0145 * thick),        # shaft
        ball(s((0.0, 0.0, 0.009)), 0.01 * thick, stiff=0.8),                             # slight anterior bow
        ellipsoid(s((-0.17, 0.0, -0.002)), 0.019 * thick, 1.1, 1.45, 0.9),               # distal flare
        ellipsoid(s((-0.196, 0.016, -0.009)), 0.0165 * thick, 1.35, 0.85, 1.05),         # condyles
        ellipsoid(s((-0.196, -0.017, -0.009)), 0.0165 * thick, 1.35, 0.85, 1.05),
    ]
    ob = metaball_mesh(name, els, res=0.0028)
    decimate(ob, tris)
    ob.data.materials.append(material("bone"))
    return ob


def rib_mb(mb, seed, n=16, sides=8, size=1.0, group="main"):
    rnd = random.Random(seed)
    R = 0.105 * size * rnd.uniform(0.9, 1.1)
    a0, a1 = math.radians(-25), math.radians(rnd.uniform(120, 140))
    pts = []
    for i in range(n):
        t = i / (n - 1)
        a = a0 + (a1 - a0) * t
        rr = R * (1 - 0.18 * t)                    # tighter curve towards the spine end
        pts.append(V(rr * math.cos(a), rr * math.sin(a), 0.03 * size * math.sin(t * math.pi) + 0.012 * t))
    pts = wobble(pts, 0.002 * size, 12, seed)

    def sc(i, n):
        t = i / (n - 1)
        if t < 0.07:
            return (0.0065 * size, 0.006 * size)        # head
        if t < 0.14:
            return (0.0045 * size, 0.004 * size)        # neck
        if t < 0.2:
            return (0.006 * size, 0.0045 * size)        # tubercle
        w = 0.006 + 0.003 * math.sin(min(1.0, (t - 0.2) / 0.6) * math.pi / 2)
        return (w * size, 0.0029 * size)
    mb.sweep(pts, prof_round(sides, 1.0, jit=0.05, rnd=rnd), scale=sc, up=V(0, 0, 1), twist=0.35, group=group)


def rib_obj(name, seed, n=16, sides=8, size=1.0, pack=True):
    mb = MB()
    rib_mb(mb, seed, n, sides, size)
    if pack:
        mb.pack(rotate=True)
    return mb.obj(name, ["bone"])


def lay_flat(ob):
    """Rest a bone on its broadest side: rotate so its smallest extent is vertical."""
    d = dims(ob)
    if d[0] < d[2] and d[0] <= d[1]:
        transform(ob, Matrix.Rotation(math.pi / 2, 4, "Y"))
    elif d[1] < d[2]:
        transform(ob, Matrix.Rotation(math.pi / 2, 4, "X"))


def pile(seed=31):
    reset()
    rnd = random.Random(seed)
    parts = []
    specs = [("rib", 1.0), ("rib", 0.95), ("femur", (1.0, 1.0, False)), ("rib", 1.05), ("rib", 0.9),
             ("femur", (0.92, 0.95, True)), ("rib", 1.0), ("femur", (0.74, 0.82, False))]
    for k, (kind, p) in enumerate(specs):
        if kind == "rib":
            ob = rib_obj(f"r{k}", seed + k, n=11, sides=6, size=p, pack=False)
        else:
            ob = femur_obj(f"f{k}", 230, *p)
        lay_flat(ob)
        transform(ob, Matrix.Rotation(rnd.uniform(0, 2 * math.pi), 4, "Z"))
        transform(ob, Matrix.Rotation(rnd.uniform(-0.15, 0.15), 4, "X"))
        parts.append(ob)
    # drop them one by one onto a height map of what is already there
    cell = 0.012
    H = {}
    for k, ob in enumerate(parts):
        ang = 2.4 * k + rnd.uniform(-0.3, 0.3)
        rad = 0.03 + 0.022 * k ** 0.7
        vs = [v.co for v in ob.data.vertices]
        cx = sum(v.x for v in vs) / len(vs)
        cy = sum(v.y for v in vs) / len(vs)
        mz = min(v.z for v in vs)
        transform(ob, Matrix.Translation(V(rad * math.cos(ang) - cx, rad * math.sin(ang) - cy, -mz)))
        vs = [v.co for v in ob.data.vertices]
        # principal horizontal direction: from the bounding box
        dx = max(v.x for v in vs) - min(v.x for v in vs)
        dy = max(v.y for v in vs) - min(v.y for v in vs)
        ax = 0 if dx >= dy else 1
        lo, hi = min(v[ax] for v in vs), max(v[ax] for v in vs)
        need = [0.0, 0.0]
        for v in vs:
            h = max((H.get((int(v.x // cell) + i, int(v.y // cell) + j), 0.0) for i in (-1, 0, 1) for j in (-1, 0, 1)))
            side = 0 if v[ax] < (lo + hi) / 2 else 1
            need[side] = max(need[side], h - v.z)
        for v in ob.data.vertices:
            f = (v.co[ax] - lo) / max(1e-6, hi - lo)
            v.co.z += need[0] + (need[1] - need[0]) * f - 0.002
        for v in ob.data.vertices:
            key = (int(v.co.x // cell), int(v.co.y // cell))
            H[key] = max(H.get(key, 0.0), v.co.z)
    select_only(parts)
    bpy.ops.object.join()
    ob = bpy.context.active_object
    ob.name = "bones_pile"
    smart_uv(ob, 66, 0.004)
    smooth(ob, 75)
    to_ground(ob)
    return ob


if __name__ == "__main__":
    reset()
    ob = femur_obj("bone_femur", 1200)
    lay_flat(ob)
    smart_uv(ob, 66, 0.004)
    smooth(ob, 75)
    to_ground(ob)
    export(ob, "bones", "bone_femur")
    preview(ob, "bone_femur")
    reset()
    ob = rib_obj("bone_rib", 5)
    smooth(ob, 60)
    to_ground(ob)
    export(ob, "bones", "bone_rib")
    preview(ob, "bone_rib", view=(0.8, -1.0, 1.2))
    ob = pile()
    export(ob, "bones", "bones_pile")
    preview(ob, "bones_pile", view=(1.0, -1.1, 1.1))
