"""Hand-forged iron chain: a 1 m length that tiles end to end, and a short
piece ending in a hinged manacle. Both hang from the origin (top end) along -Z
(Unity -Y); the next 1 m tile goes exactly 1 m lower.

blender -b -P chain.py
"""
import os
import random
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from proplib import *  # noqa: E402,F403

LINKS = 14
PITCH = 1.0 / LINKS          # inner length of a link = centre-to-centre distance
WIRE = 0.014
INNER_W = 0.022


def link_path():
    rc = INNER_W / 2 + WIRE / 2
    c = PITCH / 2 + WIRE / 2 - rc
    pts = [V(rc * math.cos(a), 0, c + rc * math.sin(a)) for a in [math.pi * k / 4 for k in range(5)]]
    pts += [V(rc * math.cos(a), 0, -c + rc * math.sin(a)) for a in [math.pi + math.pi * k / 4 for k in range(5)]]
    return pts


def add_link(mb, z, turn, rnd, seed):
    pts = wobble(link_path(), 0.0011, 45.0, seed)
    M = (Matrix.Translation(V(0, 0, z)) @ Matrix.Rotation(turn + rnd.uniform(-0.12, 0.12), 4, "Z")
         @ Matrix.Rotation(rnd.uniform(-0.04, 0.04), 4, "X"))
    pts = [M @ p for p in pts]
    mb.sweep(pts, prof_round(6, WIRE / 2, jit=0.08, rnd=rnd), closed=True, mat=0)


def straight():
    reset()
    mb = MB()
    rnd = random.Random(7)
    for i in range(LINKS):
        add_link(mb, -(i + 0.5) * PITCH, (i % 2) * math.pi / 2, rnd, i)
    mb.pack()
    ob = mb.obj("iron_chain_1m", ["rusty_iron"])
    smooth(ob, 50)
    return ob


def manacle():
    reset()
    mb = MB()
    rnd = random.Random(3)
    n = 5
    for i in range(n):
        add_link(mb, -(i + 0.5) * PITCH, (i % 2) * math.pi / 2, rnd, 40 + i)
    # the last link lies in the XZ plane when n is odd; the eye hangs at 90 degrees to it
    z_in = -(n - 0.5) * PITCH - PITCH / 2            # inner bottom of the last link
    eye_r, eye_w = 0.019, 0.006
    ez = z_in - eye_w - eye_r + 0.002
    eye = [V(0, eye_r * math.cos(a), ez + eye_r * math.sin(a)) for a in [2 * math.pi * k / 10 for k in range(10)]]
    eye = [Matrix.Rotation(0.15, 4, "Z") @ p for p in wobble(eye, 0.001, 40, 5)]
    mb.sweep(eye, prof_round(6, eye_w), closed=True)
    # lug: a short flat bar from the eye down to the cuff
    R, th, wd = 0.046, 0.0045, 0.034
    cz = ez - eye_r - 0.012 - R
    lug = [V(0, 0, ez - eye_r + 0.004), V(0, 0, cz + R + th)]
    mb.sweep(lug, prof_bar(0.004, 0.012, 0.4), up=V(1, 0, 0))
    # cuff band round the Y axis, slightly oval and dented
    ring = []
    for k in range(20):
        a = math.pi / 2 + 2 * math.pi * k / 20
        rr = R * (1 + 0.04 * math.sin(3 * a + 1.0)) * (1 + rnd.uniform(-0.015, 0.015))
        ring.append(V(rr * math.cos(a) * 1.06, rnd.uniform(-0.001, 0.001), cz + rr * math.sin(a)))
    mb.sweep(ring, prof_bar(th, wd / 2, 0.35), closed=True, up=lambda i, p: V(p.x, 0, p.z - cz))
    # hinge knuckle on one side, lock tabs and rivet on the other
    hx = -R * 1.06 - th
    mb.sweep([V(hx, -wd / 2 - 0.002, cz), V(hx, wd / 2 + 0.002, cz)], prof_round(8, 0.0075, jit=0.05, rnd=rnd),
             up=V(0, 0, 1))
    for s in (-1, 1):
        y = s * wd * 0.22
        mb.sweep([V(R * 1.06, y, cz), V(R * 1.06 + 0.024, y, cz - 0.003)], prof_bar(0.0035, 0.008, 0.4), up=V(0, 1, 0))
    mb.rivet(V(R * 1.06 + 0.018, wd * 0.22 + 0.0035, cz - 0.002), V(0, 1, 0), 0.005, 0.003)
    mb.rivet(V(R * 1.06 + 0.018, -wd * 0.22 - 0.0035, cz - 0.002), V(0, -1, 0), 0.005, 0.003)
    mb.pack()
    ob = mb.obj("iron_chain_manacle", ["rusty_iron"])
    smooth(ob, 50)
    return ob


if __name__ == "__main__":
    ob = straight()
    export(ob, "iron_chain", "iron_chain_1m")
    preview(ob, "iron_chain_1m", view=(1.0, -1.0, 0.35))
    ob = manacle()
    export(ob, "iron_chain", "iron_chain_manacle")
    preview(ob, "iron_chain_manacle", view=(1.0, -1.0, 0.35))
