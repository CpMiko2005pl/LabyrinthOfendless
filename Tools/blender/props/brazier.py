"""Forged iron brazier (fire basket) on three legs, about 0.9 m tall, open top.

blender -b -P brazier.py
"""
import os
import random
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from proplib import *  # noqa: E402,F403

Z0, Z1 = 0.575, 0.88          # basket bottom and rim
RIB_T, RIB_W = 0.004, 0.013   # half thickness, half width of the ribs
RING_T, RING_W = 0.0035, 0.016
RINGS = (Z0, 0.72, Z1 - 0.012)


def rib_r(z):
    t = min(max((z - Z0) / (Z1 - Z0), 0.0), 1.0)
    return 0.10 + 0.20 * t ** 0.75


def build(seed=4):
    reset()
    mb = MB()
    rnd = random.Random(seed)
    ring_r = {}
    for k, z in enumerate(RINGS):
        rr = rib_r(z) + RIB_T + RING_T
        ring_r[z] = rr
        n = 18 if z == Z0 else 28
        pts = [V(rr * math.cos(a), rr * math.sin(a), z) for a in [2 * math.pi * i / n for i in range(n)]]
        pts = wobble(pts, 0.003, 4.0, seed * 10 + k)
        mb.sweep(pts, prof_bar(RING_T, RING_W, 0.45), closed=True, up=lambda i, p: V(p.x, p.y, 0))
    # eight ribs, the tops scrolled outwards over the rim
    for b in range(8):
        a = 2 * math.pi * b / 8 + rnd.uniform(-0.04, 0.04)
        rad = V(math.cos(a), math.sin(a), 0)
        tang = V(-math.sin(a), math.cos(a), 0)
        prof2d = [(rib_r(Z0 + (Z1 - Z0) * i / 7), Z0 - 0.01 + (Z1 + 0.01 - Z0) * i / 7) for i in range(8)]
        curl = [(0.318, 0.925), (0.345, 0.952), (0.372, 0.955), (0.388, 0.938), (0.381, 0.918), (0.364, 0.915)]
        s = 1 + rnd.uniform(-0.12, 0.08)
        curl = [(0.30 + (r - 0.30) * s, Z1 + (z - Z1) * s) for r, z in curl]
        pts = [rad * r + V(0, 0, z) for r, z in prof2d + curl]
        pts = wobble(pts, 0.003, 3.0, seed * 100 + b)
        mb.sweep(pts, prof_bar(RIB_W, RIB_T, 0.4), up=tang)
        for z in RINGS:
            rr = ring_r[z] + RING_T
            mb.rivet(rad * rr + V(0, 0, z), rad, 0.0065, 0.004, seed=b * 5 + int(z * 100))
    # grate across the bottom ring
    for k, off in enumerate((-0.055, 0.0, 0.055)):
        L = math.sqrt(ring_r[Z0] ** 2 - off * off)
        pts = [V(-L, off, Z0 - 0.006), V(0, off + 0.002, Z0 - 0.012), V(L, off, Z0 - 0.006)]
        mb.sweep(wobble(pts, 0.002, 6, k), prof_bar(0.0065, 0.0065, 0.3), up=V(0, 0, 1))
    pts = [V(0, -ring_r[Z0], Z0 - 0.02), V(0, 0, Z0 - 0.026), V(0, ring_r[Z0], Z0 - 0.02)]
    mb.sweep(pts, prof_bar(0.0065, 0.0065, 0.3), up=V(0, 0, 1))
    # three legs with scrolled feet
    leg2d = [(0.236, 0.755), (0.19, 0.66), (0.136, 0.575), (0.15, 0.45), (0.21, 0.27), (0.29, 0.10),
             (0.335, 0.025), (0.37, 0.009), (0.40, 0.02), (0.407, 0.045), (0.392, 0.056)]
    feet = []
    for k in range(3):
        a = math.pi / 2 + 2 * math.pi * k / 3 + rnd.uniform(-0.05, 0.05)
        rad = V(math.cos(a), math.sin(a), 0)
        tang = V(-math.sin(a), math.cos(a), 0)
        pts = lerp_path([rad * r + V(0, 0, z) for r, z in leg2d[:7]], 9) + [rad * r + V(0, 0, z) for r, z in leg2d[7:]]
        pts = wobble(pts, 0.004, 2.5, seed * 7 + k)
        mb.sweep(pts, prof_bar(0.0105, 0.0105, 0.3), up=tang)
        feet.append((rad, tang))
        for z in (0.72, Z0):
            r = ring_r[z] + RING_T + 0.002
            mb.rivet(rad * (r + 0.02 if z == 0.72 else r + 0.04) + V(0, 0, z), rad, 0.007, 0.005, seed=k * 9 + int(z * 50))
    # stretcher bars between the legs
    rz = 0.27
    for k in range(3):
        (ra, _), (rb, _) = feet[k], feet[(k + 1) % 3]
        p0, p1 = ra * 0.205 + V(0, 0, rz), rb * 0.205 + V(0, 0, rz)
        mid = (p0 + p1) / 2 + V(0, 0, -0.008)
        mb.sweep(wobble([p0, mid, p1], 0.003, 5, k + 20, pin_ends=True), prof_bar(0.0075, 0.0075, 0.3), up=V(0, 0, 1))
    mb.pack()
    ob = mb.obj("iron_brazier", ["rusty_iron"])
    smooth(ob, 40)
    to_ground(ob)
    return ob


if __name__ == "__main__":
    ob = build()
    export(ob, "iron_brazier", "iron_brazier")
    preview(ob, "iron_brazier", view=(1.0, -1.2, 1.0))
