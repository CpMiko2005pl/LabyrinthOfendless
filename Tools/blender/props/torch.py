"""Wall torch: forged iron sconce with a wooden torch and a rag-wrapped head,
about 0.6 m long. The origin is the centre of the back of the wall plate; the
torch leans out along Blender -Y, which is Unity +Z (forward, away from the wall).

Materials: 0 rusty_iron, 1 wet_wood (the handle, on the wood half of the texture),
2 torch_head (the wrapped head, on the wrap half of the same texture; a material of
its own so that Unity can char it and let embers glow in it while the torch burns).

blender -b -P torch.py
"""
import os
import random
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from proplib import *  # noqa: E402,F403


def build(seed=11):
    reset()
    mb = MB()
    rnd = random.Random(seed)
    # wall plate, no back face (it sits against the wall)
    outline = []
    for k, (x, z) in enumerate(((0.032, -0.075), (0.036, 0.0), (0.03, 0.078), (0.0, 0.088), (-0.03, 0.078),
                               (-0.035, 0.0), (-0.031, -0.075), (0.0, -0.088))):
        outline.append((x * (1 + rnd.uniform(-0.05, 0.05)), z * (1 + rnd.uniform(-0.03, 0.03))))
    smooth_ol = []
    for i in range(len(outline)):
        a, b = Vector(outline[i]), Vector(outline[(i + 1) % len(outline)])
        smooth_ol += [tuple(a.lerp(b, 0.15)), tuple(a.lerp(b, 0.85))]
    mb.sweep([V(0, 0, 0), V(0, -0.009, 0)], smooth_ol, up=V(1, 0, 0), caps=(False, True), group="iron")
    for z in (-0.06, 0.062):
        mb.rivet(V(rnd.uniform(-0.003, 0.003), -0.009, z), V(0, -1, 0), 0.0075, 0.005, group="iron", seed=int(z * 100))
    # torch axis
    d = V(0, -0.42, 1).normalized()
    C = V(0, -0.135, 0.035)
    # arm from the plate up to the collar
    arm = [V(0, -0.008, -0.035), V(0, -0.05, -0.045), V(0.002, -0.095, -0.03), V(0, -0.122, -0.002),
           C - d * 0.012 + V(0, 0.026, 0)]
    mb.sweep(wobble(lerp_path(arm, 7), 0.002, 8, seed), prof_bar(0.0075, 0.0075, 0.3), up=V(1, 0, 0), group="iron")
    # collar round the torch and three prongs forming a cup
    a1 = d.orthogonal().normalized()
    a2 = d.cross(a1)
    Rc = 0.024
    ring = [C + (a1 * math.cos(t) + a2 * math.sin(t)) * Rc for t in [2 * math.pi * i / 16 for i in range(16)]]
    mb.sweep(wobble(ring, 0.0015, 20, seed + 1), prof_bar(0.003, 0.011, 0.45), closed=True,
             up=lambda i, p: p - C, group="iron")
    for k in range(3):
        t = 2 * math.pi * k / 3 + 0.4
        r = a1 * math.cos(t) + a2 * math.sin(t)
        pts = [C + r * (Rc + 0.002) + d * 0.008, C + r * (Rc + 0.006) + d * 0.04,
               C + r * (Rc + 0.016) + d * 0.07, C + r * (Rc + 0.026) + d * 0.083, C + r * (Rc + 0.032) + d * 0.078]
        mb.sweep(wobble(pts, 0.0015, 15, k + 5), prof_bar(0.0035, 0.0055, 0.4), up=r.cross(d), group="iron")
    # wooden handle
    hs = [C - d * 0.175 + V(rnd.uniform(-0.003, 0.003), 0, 0)] + [C + d * (-0.175 + 0.45 * i / 8) for i in range(1, 9)]
    hs = wobble(hs, 0.0025, 4.0, seed + 2)
    mb.sweep(hs, prof_round(7, 1.0, jit=0.06, rnd=rnd), scale=lambda i, n: 0.0165 + 0.003 * i / (n - 1),
             caps=(True, False), mat=1, group="wood")
    # rag-wrapped head: a stuffed core, then three layers of torn cloth strips wound round
    # it in alternating directions, the ends hanging loose; the top is the burnt, rounded core
    def axis_at(t):
        return C + d * (0.255 + 0.15 * t)

    def radius_at(t):
        r = 0.022 + 0.014 * math.sin(math.pi * min(1.0, t * 1.15)) ** 0.5
        if t > 0.8:
            r *= math.cos((t - 0.8) / 0.2 * 1.25) ** 0.6
        return max(r, 0.008)

    n = 19
    head = [axis_at(i / (n - 1)) for i in range(n)]
    radii = [radius_at(i / (n - 1)) * 0.92 for i in range(n)]
    head = wobble(head, 0.002, 10, seed + 3)
    mb.sweep(head, prof_round(12, 1.0, jit=0.12, rnd=rnd), scale=lambda i, n: radii[i], twist=0.6, mat=2, group="wrap")
    for layer, (t0, t1, turns, hand, lift) in enumerate(((0.02, 0.78, 3.2, 1, 0.0028), (0.08, 0.7, 2.4, -1, 0.0052),
                                                        (0.16, 0.6, 1.7, 1, 0.0074))):
        phase = rnd.uniform(0, 2 * math.pi)
        steps = 46
        strip = []
        for i in range(steps):
            t = t0 + (t1 - t0) * i / (steps - 1)
            a = phase + hand * turns * 2 * math.pi * i / (steps - 1)
            r = radius_at(t) * 0.92 + lift + 0.0012 * math.sin(i * 1.7 + layer)
            strip.append(axis_at(t) + (a1 * math.cos(a) + a2 * math.sin(a)) * r)
        strip = wobble(strip, 0.0012, 18, seed + 10 + layer)
        # the outer end hangs loose: it leaves the head and droops
        last = strip[-1]
        out = (last - axis_at(t1)).normalized()
        for k in range(1, 3):
            strip.append(last + out * 0.004 * k + V(0, 0, -0.006 * k * k))
        width = 0.0105 - 0.0012 * layer
        mb.sweep(strip, prof_bar(0.0016, width, 0.5), up=lambda i, p, s=strip: p - axis_at(
            max(0.0, min(1.0, ((p - C).dot(d) - 0.255) / 0.15))), mat=2, group="wrap")
    mb.pack(groups={"iron"})
    mb.pack(region=(0.0, 0.0, 0.5, 1.0), groups={"wood"}, rotate=False)
    mb.pack(region=(0.5, 0.0, 1.0, 1.0), groups={"wrap"}, rotate=False)
    ob = mb.obj("wall_torch", ["rusty_iron", "wet_wood"])
    head_material = material("wet_wood").copy()
    head_material.name = "torch_head"
    ob.data.materials.append(head_material)
    smooth(ob, 60)
    return ob


if __name__ == "__main__":
    ob = build()
    export(ob, "wall_torch", "wall_torch")
    preview(ob, "wall_torch", view=(1.2, -1.0, 0.5))
