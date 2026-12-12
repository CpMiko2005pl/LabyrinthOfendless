"""Bedroll: a rolled wool blanket tied with two leather straps, and the same
blanket lying unrolled and rumpled on the floor (about 1.9 x 0.7 m).
One material, dirty_cloth (wool on u < 0.85, leather straps on u >= 0.85).

blender -b -P bedroll.py
"""
import os
import random
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from proplib import *  # noqa: E402,F403

CLOTH = (0.0, 0.0, 0.85, 1.0)
LEATHER = (0.85, 0.0, 1.0, 1.0)


def rolled(seed=21):
    reset()
    mb = MB()
    rnd = random.Random(seed)
    L = 0.72
    r0, tl = 0.022, 0.02             # core radius, thickness of one (doubled) layer
    h = tl * 0.33                    # half thickness of the sheet; the rest is the visible gap
    per = 20
    steps = 75
    step = 2 * math.pi / per

    def r(t):
        return r0 + tl * t / (2 * math.pi)

    def pt(t, rr):
        return (rr * math.cos(t), rr * math.sin(t))
    th = [i * step for i in range(steps + 1)]
    contour = [pt(t, r(t) + h) for t in th[-per - 1:]] + [pt(th[-1], r(th[-1]) - h)]
    R = r(th[-1]) + h
    xs = [-L / 2 + L * i / 8 for i in range(9)]
    mb.sweep([V(x, 0, 0) for x in xs], contour, up=V(0, 1, 0), closed=False, caps=(False, False), group="cloth")
    # end faces: the spiral of the rolled sheet, with a dark recessed backing behind the gaps
    for s in (-1, 1):
        x = s * L / 2
        outer = [mb.bm.verts.new(V(x, *pt(t, r(t) + h))) for t in th]
        inner = [mb.bm.verts.new(V(x, *pt(t, r(t) - h))) for t in th]
        fs = []
        for i in range(steps):          # quad strip along the spiral: no concave n-gon to triangulate
            q = [outer[i], outer[i + 1], inner[i + 1], inner[i]]
            if s < 0:
                q.reverse()
            fs.append(mb.face(q, [(s * v.co.y, v.co.z) for v in q]))
        mb.islands.append(Island(fs, "cloth"))
        disc = [mb.bm.verts.new(V(x - s * 0.02, R * 0.98 * math.cos(a), R * 0.98 * math.sin(a)))
                for a in [2 * math.pi * k / 12 for k in range(12)]]
        if s < 0:
            disc.reverse()
        f = mb.face(disc, [(s * v.co.y, v.co.z) for v in disc])
        mb.islands.append(Island([f], "leather"))      # dark leather texels read as shadow in the gaps
    # leather straps with a loose tail
    straps = []
    for k, xs0 in enumerate((-0.2, 0.21)):
        rr = R + 0.0035
        ring = [V(xs0 + rnd.uniform(-0.002, 0.002), rr * math.cos(a), rr * math.sin(a))
                for a in [2 * math.pi * i / 22 for i in range(22)]]
        straps.append(mb.sweep(ring, prof_bar(0.0025, 0.016, 0.3), closed=True,
                               up=lambda i, p: V(0, p.y, p.z), group="leather"))
        a0 = 0.9 + k * 0.5
        base = V(xs0, rr * math.cos(a0), rr * math.sin(a0))
        tang = V(0, -math.sin(a0), math.cos(a0))
        out = V(0, math.cos(a0), math.sin(a0))
        tail = [base, base + tang * 0.03 + out * 0.004, base + tang * 0.055 + out * 0.012 + V(0, 0, -0.012),
                base + tang * 0.07 + out * 0.02 + V(0, 0, -0.035)]
        straps.append(mb.sweep(tail, prof_bar(0.0025, 0.015, 0.3), up=out, group="leather"))
    mb.pack(CLOTH, groups={"cloth"})
    mb.pack(LEATHER, groups={"leather"})
    # squeeze under the straps, flare at the ends, lumpy wool, flattened underneath
    off = V(rnd.uniform(0, 50), rnd.uniform(0, 50), 0)
    for v in mb.bm.verts:
        x, y, z = v.co
        s = 1 - 0.1 * (math.exp(-((x + 0.2) / 0.04) ** 2) + math.exp(-((x - 0.21) / 0.04) ** 2))
        s *= 1 + 0.05 * (abs(x) / (L / 2)) ** 4
        y, z = y * s, z * s * 0.94
        n = noise.noise_vector(V(x, y, z) * 6 + off) * 0.008
        x, y, z = x + n.x * 0.5 + 0.012 * math.sin(y * 9) * (x / L), y + n.y, z + n.z
        if z < -0.075:
            z = -0.075 + (z + 0.075) * 0.3
        v.co = V(x, y, z)
    ob = mb.obj("bedroll_rolled", ["dirty_cloth"])
    smooth(ob, 55)
    to_ground(ob)
    return ob


def flat(seed=22):
    reset()
    mb = MB()
    rnd = random.Random(seed)
    LX, LY = 1.9, 0.72
    NX, NY = 54, 20
    off = V(rnd.uniform(0, 50), rnd.uniform(0, 50), 0)
    wr = [(rnd.uniform(-0.8, 0.6), rnd.uniform(-0.25, 0.25), rnd.uniform(0, math.pi), rnd.uniform(0.05, 0.09),
           rnd.uniform(0.03, 0.06), rnd.uniform(0.2, 0.45)) for _ in range(9)]

    def height(x, y):
        hgt = 0.006
        for cx, cy, ang, w, a, ln in wr:     # wrinkles: ridges along a direction
            dx, dy = x - cx, y - cy
            along = dx * math.cos(ang) + dy * math.sin(ang)
            across = -dx * math.sin(ang) + dy * math.cos(ang)
            hgt += a * math.exp(-(across / w) ** 2) * math.exp(-(along / ln) ** 2)
        hgt += 0.06 * math.exp(-((x - 0.78) / 0.07) ** 2) * (0.7 + 0.3 * math.sin(y * 5))   # turned-down head end
        hgt += 0.03 * max(0.0, noise.noise(V(x, y, 0) * 2.2 + off) + 0.3)
        hgt += 0.02 * math.exp(-((x + 0.1) / 0.35) ** 2 - (y / 0.2) ** 2)                      # where someone lay
        edge = min(1.0, (LX / 2 - abs(x)) / 0.06, (LY / 2 - abs(y)) / 0.06)
        return max(0.0, hgt * (0.25 + 0.75 * max(0.0, edge)))
    grid = []
    for i in range(NX + 1):
        row = []
        for j in range(NY + 1):
            x = -LX / 2 + LX * i / NX
            y = -LY / 2 + LY * j / NY
            d = noise.noise_vector(V(x, y, 0) * 3 + off) * 0.018
            if i in (0, NX) or j in (0, NY):
                d *= 1.4
            row.append(mb.bm.verts.new(V(x + d.x, y + d.y, height(x, y))))
        grid.append(row)
    faces = []
    for i in range(NX):
        for j in range(NY):
            vs = (grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1])
            faces.append(mb.face(vs, [(-v.co.y, v.co.x) for v in vs]))
    mb.islands.append(Island(faces, "cloth"))
    # thin rim down to the floor, one island per side
    border = ([grid[i][0] for i in range(NX + 1)], [grid[NX][j] for j in range(NY + 1)],
              [grid[i][NY] for i in range(NX, -1, -1)], [grid[0][j] for j in range(NY, -1, -1)])
    for side in border:
        fs = []
        lows = []
        for v in side:
            c = v.co
            o = V(c.x, c.y, 0).normalized() * 0.004
            lows.append(mb.bm.verts.new(V(c.x + o.x, c.y + o.y, 0.0)))
        acc = [0.0]
        for a, b in zip(side, side[1:]):
            acc.append(acc[-1] + (b.co - a.co).length)
        for k in range(len(side) - 1):
            vs = (lows[k], lows[k + 1], side[k + 1], side[k])
            uvs = [(acc[k], 0.0), (acc[k + 1], 0.0), (acc[k + 1], max(0.01, side[k + 1].co.z)), (acc[k], max(0.01, side[k].co.z))]
            fs.append(mb.face(vs, uvs))
        mb.islands.append(Island(fs, "cloth"))
    mb.pack(CLOTH)
    ob = mb.obj("bedroll_flat", ["dirty_cloth"])
    smooth(ob, 70)
    to_ground(ob)
    return ob


if __name__ == "__main__":
    ob = rolled()
    export(ob, "bedroll", "bedroll_rolled")
    preview(ob, "bedroll_rolled")
    ob = flat()
    export(ob, "bedroll", "bedroll_flat")
    preview(ob, "bedroll_flat", view=(1.0, -0.8, 0.9))
