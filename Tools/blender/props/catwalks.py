"""Blender 5.1 -b --factory-startup -P Tools/blender/props/catwalks.py -- [preview] [names]

Catwalk modules for the hunters' runs over the wall crowns (package AO part 3, Scripts/Catwalks/),
in the look of gpt3's decks (hunter_quarter.py: same beams, planks, posts, lashings and textures,
so they join his Walk and Break decks without a seam):

  Span        2 m deck over a pillar, rails both sides, one post pair in the middle.
  SpanOpen    the same with the back rail left open (posts at +-0.45 m), for a ladder over the wall.
  Ramp05/10   2 m deck rising 0.5 / 1.0 m toward +X, posts upright, rails following the slope.
  Ladder08/10/12  a lashed ladder 8 / 10 / 12 m tall, poles 0.62 m apart, rungs every 0.3 m; the
              runtime picks the nearest and scales it to the crown.

X along the wall, -Y toward the corridor the deck overhangs, deck underside (the crown) at zero,
ladder foot at zero. Three LODs each, exported together to Models/Props/Catwalks/Catwalks.fbx.
-- preview renders Cycles proofs to %TEMP%/labyrinth_props/.
"""
import os
import random
import sys
from math import cos, pi, sin

import bpy

sys.path.insert(0, os.path.dirname(__file__))
import proplib as p

folder = "Catwalks"
# gpt3's textures, so the modules and his decks share one look.
root = os.path.join(p.PROPS, "HunterQuarter", "textures")
sets = ["rough_wood", "hessian_230"]


def texture(name, kind):
    return os.path.join(root, f"{name}_{kind}_1k.jpg")


p.tex_path = texture
lod = 0
mesh = None
j = None
DECK_Z = .22


# ---- the helpers of hunter_quarter.py, unchanged -------------------------------------------

def bar(a, b, r=.065, w=None, m=0):
    w = w or r
    shape = p.prof_bar(r, w, .23) if lod == 0 else [(r, w), (-r, w), (-r, -w), (r, -w)]
    mesh.sweep([a, b], shape, mat=m, twist=j(-.045, .045))


def rod(path, r, m=1, scale=1., loop=False, n=9):
    mesh.sweep(path, p.prof_round(max(4, n // (lod + 1)), r, jit=.045), mat=m, scale=scale, closed=loop)


def ring(x, y, z, r, t=.018, m=1, tilt=.014):
    n = [11, 7, 5][lod]
    rod([(x + r * cos(a), y + r * sin(a), z + tilt * cos(a)) for a in (2 * pi * i / n for i in range(n))], t, m, loop=True, n=5)


def tie(x, y, z, r=.095):
    if lod < 2:
        for i in range(3 if not lod else 1):
            ring(x, y, z + i * .031, r, .019 if not lod else .036)
        if not lod:
            rod([(x, y - r, z + .07), (x + .025, y - r - .024, z), (x - .03, y - r - .04, z - .12)], .014)


def rail(a, b):
    for h in (.48, .99):
        if lod == 2 and h < .8:
            continue
        n = [12, 6, 3][lod]
        rod([p.V(a).lerp(p.V(b), i / n) + p.V(0, 0, h - .19 * sin(pi * i / n)) for i in range(n + 1)], .026)


# ---- the modules ---------------------------------------------------------------------------

def span(rise=0., open_back=False):
    """A 2 m deck from x = -1 to 1 whose planks climb `rise` metres toward +x."""
    def z(x):
        return DECK_Z + rise * (min(max(x, -1.), 1.) + 1.) * .5

    for y in (-.58, .58):
        bar((-1.06, y, z(-1.06) - .13), (1.06, y, z(1.06) - .13), .09)
    for i in range(8):
        x = -.875 + i * .25
        bar((x, j(-.84, -.74), z(x) + j(-.015, .015)), (x + j(-.02, .02), j(.77, .85), z(x)), .048, .118)
    for y in (-.7, .7):
        # The neighbours' end posts stand 0.16 m inside their ends: the rails reach them.
        posts = [-.45, .45] if (open_back and y > 0) else [0.]
        for x in posts:
            bar((x, y, z(x) - .38), (x + j(-.06, .06), y, z(x) + j(1.05, 1.32)), .055)
            tie(x, y, z(x) + .95, .076)
        if open_back and y > 0:
            rail((-1.16, y, z(-1.16)), (-.45, y, z(-.45)))
            rail((.45, y, z(.45)), (1.16, y, z(1.16)))
        else:
            rail((-1.16, y, z(-1.16)), (0., y, z(0.)))
            rail((0., y, z(0.)), (1.16, y, z(1.16)))


def ladder(height):
    """Two lashed poles 0.62 m apart, rungs every 0.3 m, the poles 0.9 m above the top rung's crown."""
    top = height + .9
    for x in (-.31, .31):
        rod([(x + j(-.02, .02), 0, 0), (x + j(-.015, .015), j(-.01, .01), top * .5), (x, 0, top)], .045, m=0, n=12)
    rungs = int((height + .55) / .3)
    for i in range(1, rungs + 1):
        zz = i * .3 + j(-.02, .02)
        bar((-.34, j(-.01, .01), zz), (.34, j(-.01, .01), zz + j(-.015, .015)), .03, .04)
        if lod == 0 and i % 4 == 0:
            for x in (-.31, .31):
                tie(x, 0, zz - .03, .062)


models = {
    "CatwalkSpan": lambda: span(),
    "CatwalkSpanOpen": lambda: span(open_back=True),
    "CatwalkRamp05": lambda: span(.5),
    "CatwalkRamp10": lambda: span(1.),
    "CatwalkLadder08": lambda: ladder(8),
    "CatwalkLadder10": lambda: ladder(10),
    "CatwalkLadder12": lambda: ladder(12),
}

argv = p.args()
proof = "preview" in argv
wanted = set(argv) - {"preview"}
p.reset()
exported = []
for name, build in models.items():
    if wanted and name not in wanted:
        continue
    if proof:
        p.reset()
    objects = []
    for lod in range(1 if proof else 3):
        random.seed(1977)
        j = random.Random(sum(map(ord, name))).uniform
        mesh = p.MB()
        build()
        density = mesh.pack(region=(0, 0, 1, 1), margin=.002, rotate=False)
        assert density > 0
        ob = mesh.obj(name + "_LOD" + str(lod), sets)
        p.select_only([ob])
        bpy.ops.object.material_slot_remove_unused()
        objects.append(ob)
        print(name, lod, p.triangles(ob), p.dims(ob))
    if proof:
        p.preview(objects, name, view=(.52, -1, .37) if "Ladder" not in name else (.9, -1, .3), samples=8)
    exported += objects

if not proof and exported:
    # Export outside Assets so the importer only sees a complete file.
    staging = os.path.join(p.ROOT, "Temp", "CatwalkExport")
    path = p.export(exported, staging, "Catwalks")
    target = os.path.join(p.PROPS, folder, "Catwalks.fbx")
    os.makedirs(os.path.dirname(target), exist_ok=True)
    os.replace(path, target)
    print("MOVED ->", target)
