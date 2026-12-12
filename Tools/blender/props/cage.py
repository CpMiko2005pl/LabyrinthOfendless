"""Riveted iron gibbet cage, about 1.8 m tall and 0.6 m across, ring on top;
plus a variant lying on its side, dented and bent;
plus the hunters' captive cage (package AK): a box of square iron bars 1.7 x 1.6 m and 2 m
tall on a deck of wet planks, a barred door on the front with a hasp and a padlock.

blender -b -P cage.py                 upright and lying gibbet cages
blender -b -P cage.py -- captive      the captive cage only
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


# ---------------------------------------------------------------- the captive cage
# Blender X across the front, Y front to back (the door on -Y), Z up; origin on the floor
# under the middle. Three objects, so the game can swing the door and drop the lock:
#   captive_cage   frame, bars, roof and the plank deck (materials rusty_iron, wet_wood)
#   captive_door   the barred door; origin on its hinge axis at the floor, it swings about Z
#   captive_lock   the padlock; origin where its shackle hangs in the hasp

CW, CD, CH = 1.7, 1.6, 2.0        # outer width, depth, height
DECK = 0.17                       # top of the plank deck
DOOR_W = 0.8
DOOR_X0 = -0.42                   # hinge side of the door opening
LOCK_Z = 1.05


def _bars(mb, xs, y, z0, z1, rnd, seed):
    bar = prof_bar(0.016, 0.016, 0.3)   # square bars, 32 mm across (judged too thin at 22 mm)
    for i, x in enumerate(xs):
        pts = [V(x, y, z0)] + [V(x, y, z0 + (z1 - z0) * k / 4) for k in range(1, 4)] + [V(x, y, z1)]
        pts = wobble(pts, 0.004, 2.0, seed + i, pin_ends=True)
        mb.sweep(pts, bar, up=V(1, 0, 0), twist=rnd.uniform(-0.1, 0.1))


def _side_bars(mb, ys, x, z0, z1, rnd, seed):
    bar = prof_bar(0.016, 0.016, 0.3)
    for i, y in enumerate(ys):
        pts = [V(x, y, z0)] + [V(x, y, z0 + (z1 - z0) * k / 4) for k in range(1, 4)] + [V(x, y, z1)]
        pts = wobble(pts, 0.004, 2.0, seed + i, pin_ends=True)
        mb.sweep(pts, bar, up=V(0, 1, 0), twist=rnd.uniform(-0.1, 0.1))


def _spread(a, b, step):
    n = max(1, int(round((b - a) / step)))
    return [a + (b - a) * (i + 0.5) / n for i in range(n)]


def _rim(mb, z, strap, seed):
    """A flat strap right round the cage at height z, riveted to the posts."""
    hx, hy = CW / 2 + 0.014, CD / 2 + 0.014
    for k, (a, b, up) in enumerate(((V(-hx, -hy, z), V(hx, -hy, z), V(0, -1, 0)), (V(hx, -hy, z), V(hx, hy, z), V(1, 0, 0)),
                                    (V(hx, hy, z), V(-hx, hy, z), V(0, 1, 0)), (V(-hx, hy, z), V(-hx, -hy, z), V(-1, 0, 0)))):
        pts = wobble([a, (a + b) * 0.5, b], 0.003, 3.0, seed + k, pin_ends=True)
        mb.sweep(pts, strap, up=up)


def build_captive(seed=7):
    reset()
    rnd = random.Random(seed)
    iron = MB()
    post = prof_bar(0.024, 0.024, 0.3)
    strap = prof_bar(0.004, 0.028, 0.45)
    hx, hy = CW / 2, CD / 2
    for sx in (-1, 1):
        for sy in (-1, 1):
            iron.sweep([V(sx * hx, sy * hy, 0.0), V(sx * hx, sy * hy, CH)], post, up=V(1, 0, 0))
    # The door opening has posts of its own.
    for x in (DOOR_X0 - 0.02, DOOR_X0 + DOOR_W + 0.04):
        iron.sweep([V(x, -hy, 0.0), V(x, -hy, CH)], prof_bar(0.017, 0.017, 0.3), up=V(1, 0, 0))
    for k, z in enumerate((DECK + 0.02, 1.05, CH - 0.02)):
        _rim(iron, z, strap, seed * 10 + k * 4)
    # Bars: back, both sides, the front either side of the door, and across the roof.
    _bars(iron, _spread(-hx + 0.03, hx - 0.03, 0.14), hy, DECK - 0.05, CH, rnd, 100)
    _side_bars(iron, _spread(-hy + 0.03, hy - 0.03, 0.14), -hx, DECK - 0.05, CH, rnd, 200)
    _side_bars(iron, _spread(-hy + 0.03, hy - 0.03, 0.14), hx, DECK - 0.05, CH, rnd, 300)
    _bars(iron, _spread(-hx + 0.03, DOOR_X0 - 0.05, 0.14), -hy, DECK - 0.05, CH, rnd, 400)
    _bars(iron, _spread(DOOR_X0 + DOOR_W + 0.07, hx - 0.03, 0.14), -hy, DECK - 0.05, CH, rnd, 500)
    bar = prof_bar(0.015, 0.015, 0.3)
    for i, x in enumerate(_spread(-hx + 0.03, hx - 0.03, 0.2)):
        pts = wobble([V(x, -hy, CH), V(x, 0, CH + 0.012), V(x, hy, CH)], 0.004, 2.0, 600 + i, pin_ends=True)
        iron.sweep(pts, bar, up=V(0, 0, 1))
    for y in (-hy * 0.33, hy * 0.33):
        iron.sweep([V(-hx, y, CH + 0.024), V(hx, y, CH + 0.024)], prof_bar(0.028, 0.004, 0.45), up=V(0, 0, 1))
    # Rivets where the rims cross the posts.
    for z in (DECK + 0.02, 1.05, CH - 0.02):
        for sx in (-1, 1):
            for sy in (-1, 1):
                iron.rivet(V(sx * (hx + 0.02), sy * hy, z), V(sx, 0, 0), 0.009, 0.006, seed=int(z * 100) + sx * 3 + sy)
                iron.rivet(V(sx * hx, sy * (hy + 0.02), z), V(0, sy, 0), 0.009, 0.006, seed=int(z * 100) + sx * 5 + sy)
    # The staple the hasp closes over, on the latch-side post.
    lx = DOOR_X0 + DOOR_W + 0.04
    staple = [V(lx, -hy - 0.02, LOCK_Z - 0.03), V(lx, -hy - 0.055, LOCK_Z - 0.03), V(lx, -hy - 0.055, LOCK_Z + 0.03), V(lx, -hy - 0.02, LOCK_Z + 0.03)]
    iron.sweep(staple, prof_round(6, 0.006), up=V(1, 0, 0))

    # The deck: two skids and planks across them, some short, gaps between.
    wood = []
    for x in (-hx + 0.2, hx - 0.2):
        wood.append(([V(x, -hy + 0.02, 0.045), V(x, hy - 0.02, 0.045)], prof_bar(0.05, 0.045, 0.15), V(0, 0, 1)))
    n = 8
    for i in range(n):
        y = -hy + 0.04 + (CD - 0.08) * (i + 0.5) / n
        a = -hx + 0.03 + rnd.uniform(0, 0.03)
        b = hx - 0.03 - rnd.uniform(0, 0.03)
        pts = wobble([V(a, y, DECK - 0.02), V((a + b) / 2, y, DECK - 0.02 - rnd.uniform(0, 0.01)), V(b, y, DECK - 0.02)], 0.004, 2.0, 700 + i, pin_ends=True)
        wood.append((pts, prof_bar(0.02, (CD - 0.08) / n * 0.5 - 0.006, 0.25), V(0, 0, 1)))
    for pts, prof, up in wood:
        iron.sweep(pts, prof, up=up, mat=1, group="wood")
    iron.pack(groups=None)
    cage = iron.obj("captive_cage", ["rusty_iron", "wet_wood"])
    smooth(cage, 35)

    # The door, built about its hinge: the opening runs from x = 0 to DOOR_W on y = 0.
    door = MB()
    dz0, dz1 = DECK + 0.06, CH - 0.08
    frame = prof_bar(0.004, 0.025, 0.45)
    for k, (a, b, up) in enumerate(((V(0.02, 0, dz0), V(DOOR_W, 0, dz0), V(0, 0, 1)), (V(0.02, 0, dz1), V(DOOR_W, 0, dz1), V(0, 0, 1)),
                                    (V(0.02, 0, 1.05), V(DOOR_W, 0, 1.05), V(0, 0, 1)))):
        door.sweep([a, b], frame, up=up)
    for x in (0.03, DOOR_W - 0.01):
        door.sweep([V(x, 0, dz0 - 0.02), V(x, 0, dz1 + 0.02)], prof_bar(0.012, 0.012, 0.3), up=V(1, 0, 0))
    _bars(door, _spread(0.06, DOOR_W - 0.04, 0.14), 0.0, dz0, dz1, rnd, 800)
    for z in (dz0 + 0.15, dz1 - 0.15):   # hinge loops round the post
        loop = [V(0.02 + 0.025 * math.cos(a), 0.025 * math.sin(a), z) for a in [2 * math.pi * i / 10 for i in range(10)]]
        door.sweep(loop, prof_bar(0.004, 0.02, 0.4), closed=True, up=V(0, 0, 1))
    # The hasp: a strap off the latch edge with a slot the staple goes through.
    hasp = [V(DOOR_W - 0.09, -0.016, LOCK_Z), V(DOOR_W + 0.02, -0.016, LOCK_Z), V(DOOR_W + 0.06, -0.03, LOCK_Z)]
    door.sweep(hasp, prof_bar(0.004, 0.022, 0.4), up=V(0, -1, 0))
    for x in (DOOR_W - 0.07, DOOR_W - 0.02):
        door.rivet(V(x, -0.021, LOCK_Z), V(0, -1, 0), 0.007, 0.004, seed=int(x * 100))
    door.pack()
    door_ob = door.obj("captive_door", ["rusty_iron"])
    smooth(door_ob, 35)

    # The padlock: a heavy body and a round shackle, hanging from the staple.
    lock = MB()
    body = [V(0, -0.012, -0.03), V(0, -0.012, -0.1)]
    lock.sweep(body, prof_bar(0.034, 0.014, 0.35), up=V(1, 0, 0))
    shackle = [V(0.022 * math.cos(a), -0.012, -0.03 + 0.03 * math.sin(a)) for a in [math.pi * i / 8 for i in range(9)]]
    lock.sweep(shackle, prof_round(6, 0.0055), up=V(0, 1, 0))
    lock.rivet(V(0, -0.027, -0.075), V(0, -1, 0), 0.008, 0.002, sides=6, seed=3)   # keyhole boss
    lock.pack()
    lock_ob = lock.obj("captive_lock", ["rusty_iron"])
    smooth(lock_ob, 35)
    return cage, door_ob, lock_ob


def place_captive_parts(cage, door, lock, open_angle=0.0):
    """Moves door and lock to where they sit on the cage (for the preview only; the export keeps
    each origin where the game turns it)."""
    door.location = (DOOR_X0, -CD / 2, 0.0)
    door.rotation_euler = (0.0, 0.0, math.radians(open_angle))
    lock.location = (DOOR_X0 + DOOR_W + 0.04, -CD / 2 - 0.05, LOCK_Z)


if __name__ == "__main__":
    which = (args() or ["both"])[0] or "both"
    if which == "captive":
        cage, door, lock = build_captive()
        export([cage, door, lock], "captive_cage", "captive_cage")
        place_captive_parts(cage, door, lock)
        preview([cage, door, lock], "captive_cage", view=(1.1, -1.5, 0.75), lens=35)
        place_captive_parts(cage, door, lock, open_angle=-100.0)
        lock.location = (0.6, -1.0, 0.01)
        preview([cage, door, lock], "captive_cage_open", view=(0.9, -1.6, 0.9), lens=35)
        sys.exit(0)
    if which in ("both", "upright"):
        ob = build(1)
        export(ob, "iron_gibbet_cage", "iron_gibbet_cage")
        preview(ob, "iron_gibbet_cage")
    if which in ("both", "lying"):
        ob = build(2, lying=True)
        export(ob, "iron_gibbet_cage", "iron_gibbet_cage_fallen")
        preview(ob, "iron_gibbet_cage_fallen")
