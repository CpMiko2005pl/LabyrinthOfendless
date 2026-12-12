"""Riveted iron gibbet cage, about 1.8 m tall and 0.6 m across, ring on top;
plus a variant lying on its side, dented and bent.

blender -b -P cage.py
"""
import os
import random
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from proplib import *  # noqa: E402,F403

HOOPS = (0.04, 0.52, 0.98, 1.40)
TOP = 1.40
APEX = 1.58
BARS = 12
BAR = 0.008          # half size of the square bars
STRAP_T, STRAP_W = 0.003, 0.02   # half thickness, half width of the flat straps


def radius(z):
    return 0.27 + 0.035 * math.sin(math.pi * min(max(z, 0), TOP) / TOP)


def build(seed, lying=False):
    reset()
    mb = MB()
    rnd = random.Random(seed)
    strap = prof_bar(STRAP_T, STRAP_W, 0.45)
    bar = prof_bar(BAR, BAR, 0.32)
    hoop_r = {}
    # hoops: flat straps outside the bars
    for k, z in enumerate(HOOPS):
        rr = radius(z) + BAR + STRAP_T
        hoop_r[z] = rr
        pts = [V(rr * math.cos(a), rr * math.sin(a), z) for a in [2 * math.pi * i / 28 for i in range(28)]]
        pts = wobble(pts, 0.004, 3.0, seed * 10 + k)
        mb.sweep(pts, strap, closed=True, up=lambda i, p: V(p.x, p.y, 0))
    # vertical bars
    for b in range(BARS):
        a = 2 * math.pi * (b + 0.5) / BARS + rnd.uniform(-0.03, 0.03)
        zs = [0.0 + 0.012 * rnd.random()] + [TOP * i / 6 for i in range(1, 6)] + [TOP + 0.02]
        pts = [V(radius(z) * math.cos(a), radius(z) * math.sin(a), z) for z in zs]
        pts = wobble(pts, 0.005, 2.2, seed * 100 + b)
        mb.sweep(pts, bar, up=V(math.cos(a), math.sin(a), 0), twist=rnd.uniform(-0.15, 0.15))
        for z in HOOPS:
            rr = hoop_r[z] + STRAP_T
            mb.rivet(V(rr * math.cos(a), rr * math.sin(a), z), V(math.cos(a), math.sin(a), 0), 0.0075, 0.005, seed=b * 7 + int(z * 10))
    # dome: two crossing straps from the top hoop to the apex
    centre = V(0, 0, TOP - 0.25)
    for k, a in enumerate((0.0, math.pi / 2)):
        out = []
        rr = hoop_r[TOP] + STRAP_T * 2 * (k + 1)
        for i in range(17):
            t = math.pi * i / 16
            h = math.sin(t)
            out.append(V(rr * math.cos(t) * math.cos(a), rr * math.cos(t) * math.sin(a), TOP + (APEX - TOP + k * 0.006) * h))
        out = wobble(out, 0.004, 3.0, seed + 31 * k)
        mb.sweep(out, strap, up=lambda i, p: p - centre)
        for s in (0, 16):
            p = out[s]
            n = V(p.x, p.y, 0).normalized()
            mb.rivet(p + n * STRAP_T * 1.2, n, 0.0075, 0.005, seed=k * 3 + s)
    mb.rivet(V(0, 0, APEX + 0.006 + STRAP_T * 2), V(0, 0, 1), 0.01, 0.006)
    # stem and hanging ring
    stem = [V(0, 0, APEX), V(0.003, 0, APEX + 0.05), V(0, 0.002, APEX + 0.09)]
    mb.sweep(stem, prof_bar(0.01, 0.01, 0.3), up=V(1, 0, 0))
    ring_c = V(0, 0, APEX + 0.09 + 0.05)
    R = 0.06
    ring = [ring_c + V(0, R * math.cos(a), R * math.sin(a)) for a in [2 * math.pi * i / 14 for i in range(14)]]
    ring = wobble(ring, 0.003, 8.0, seed + 5)
    ring_rings = mb.sweep(ring, prof_round(7, 0.011, jit=0.06, rnd=rnd), closed=True)
    # floor: four straps in a # pattern under the bottom hoop
    for k, (dx, dy, off) in enumerate(((1, 0, -0.09), (1, 0, 0.09), (0, 1, -0.09), (0, 1, 0.09))):
        L = math.sqrt(max(0.0, hoop_r[HOOPS[0]] ** 2 - off * off))
        z = 0.012 + (0.0065 if dy else 0.0)
        pts = []
        for i in range(5):
            t = -L + 2 * L * i / 4
            sag = -0.004 * (1 - (t / L) ** 2)
            pts.append(V(t * dx + off * dy, t * dy + off * dx, z + sag))
        pts = wobble(pts, 0.003, 4.0, seed + 50 + k, pin_ends=True)
        mb.sweep(pts, prof_bar(STRAP_W * 0.8, STRAP_T, 0.45), up=V(-dy, dx, 0))
        for p in (pts[0], pts[-1]):
            mb.rivet(p + V(0, 0, -STRAP_T - 0.001), V(0, 0, -1), 0.007, 0.004)
    if lying:
        ring_verts = {v for r in ring_rings for v in r}
        pivot = V(0, 0, APEX + 0.09)
        Ry = Matrix.Rotation(math.radians(90), 4, "Y")
        for v in mb.bm.verts:
            p = v.co.copy()
            if v in ring_verts:            # the ring flops down to hang from the stem
                p = pivot + Matrix.Rotation(math.radians(-82), 3, "Y") @ Matrix.Rotation(0.5, 3, "Z") @ (p - pivot)
            p = Ry @ p
            x, y, z = p
            g = math.exp(-((x - 0.75) / 0.32) ** 2)
            if z > 0:                      # crushed upper side
                z -= 0.11 * g * (z / 0.31) ** 1.5
                y += 0.05 * g * (z / 0.31)
            z += 0.05 * ((x - 0.85) / 0.9) ** 2           # bowed along its length
            y += 0.03 * math.sin(x * 2.1)
            if z < -0.24:                  # flattened where it hit the floor
                z = -0.24 + (z + 0.24) * 0.35
            v.co = V(x, y, z)
    mb.pack()
    name = "iron_gibbet_cage_fallen" if lying else "iron_gibbet_cage"
    ob = mb.obj(name, ["rusty_iron"])
    smooth(ob, 40)
    to_ground(ob)
    return ob


if __name__ == "__main__":
    which = (args() or ["both"])[0] or "both"
    if which in ("both", "upright"):
        ob = build(1)
        export(ob, "iron_gibbet_cage", "iron_gibbet_cage")
        preview(ob, "iron_gibbet_cage")
    if which in ("both", "lying"):
        ob = build(2, lying=True)
        export(ob, "iron_gibbet_cage", "iron_gibbet_cage_fallen")
        preview(ob, "iron_gibbet_cage_fallen")
