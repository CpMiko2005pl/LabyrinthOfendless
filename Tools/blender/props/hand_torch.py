"""Hand torch of the Cultists: the wooden torch and rag-wrapped head of the wall torch
(torch.py) without the iron sconce, on a longer handle for carrying, about 0.66 m.
The origin is the grip, where the fist closes round the handle; the torch points
up along Blender +Z, which is Unity +Y.

Materials: 0 wet_wood (the handle, on the wood half of the texture), 1 torch_head
(the wrapped head, on the wrap half of the same texture), the same split as the wall
torch, so Unity reuses M_Prop_wet_wood and M_Prop_torch_head.

blender -b -P hand_torch.py
"""
import os
import random
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from proplib import *  # noqa: E402,F403


def build(seed=23):
    reset()
    mb = MB()
    rnd = random.Random(seed)
    d = V(0, 0, 1)
    a1 = V(1, 0, 0)
    a2 = V(0, 1, 0)
    # the grip is 0.16 m above the butt; the handle thickens toward the head
    bottom = -0.16
    top = 0.36
    n = 12
    hs = [V(rnd.uniform(-0.002, 0.002), rnd.uniform(-0.002, 0.002), bottom + (top - bottom) * i / (n - 1)) for i in range(n)]
    hs = wobble(hs, 0.0025, 4.0, seed + 2)
    mb.sweep(hs, prof_round(7, 1.0, jit=0.06, rnd=rnd), scale=lambda i, n: 0.0155 + 0.004 * i / (n - 1),
             caps=(True, False), mat=0, group="wood")

    # rag-wrapped head, as on the wall torch but a little fuller
    def axis_at(t):
        return d * (top - 0.04 + 0.17 * t)

    def radius_at(t):
        r = 0.024 + 0.016 * math.sin(math.pi * min(1.0, t * 1.15)) ** 0.5
        if t > 0.8:
            r *= math.cos((t - 0.8) / 0.2 * 1.25) ** 0.6
        return max(r, 0.009)

    m = 19
    head = [axis_at(i / (m - 1)) for i in range(m)]
    radii = [radius_at(i / (m - 1)) * 0.92 for i in range(m)]
    head = wobble(head, 0.002, 10, seed + 3)
    mb.sweep(head, prof_round(12, 1.0, jit=0.12, rnd=rnd), scale=lambda i, n: radii[i], twist=0.6, mat=1, group="wrap")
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
            max(0.0, min(1.0, (p.z - (top - 0.04)) / 0.17))), mat=1, group="wrap")
    mb.pack(region=(0.0, 0.0, 0.5, 1.0), groups={"wood"}, rotate=False)
    mb.pack(region=(0.5, 0.0, 1.0, 1.0), groups={"wrap"}, rotate=False)
    ob = mb.obj("hand_torch", ["wet_wood"])
    head_material = material("wet_wood").copy()
    head_material.name = "torch_head"
    ob.data.materials.append(head_material)
    smooth(ob, 60)
    return ob


if __name__ == "__main__":
    ob = build()
    export(ob, "hand_torch", "hand_torch")
    preview(ob, "hand_torch", view=(1.0, -1.2, 0.4))
