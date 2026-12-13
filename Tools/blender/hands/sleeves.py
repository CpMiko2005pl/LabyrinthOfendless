# First-person arms, step 3: the sleeves of a worn work jacket. A tube cut to the arm's own cross
# sections is let grow a little in Blender's cloth solver between two pinned ends, so it buckles
# into real folds over the forearm; a sewn cuff closes it. Adds "Sleeves" to the arms file.
#   blender -b --factory-startup --python sleeves.py -- arms=<arms.blend> out=<dressed.blend>
import bpy, sys, math
import numpy as np
from mathutils import Vector, Matrix, noise

A = dict(a.split("=", 1) for a in sys.argv[sys.argv.index("--") + 1:])
bpy.ops.wm.open_mainfile(filepath=A["arms"])
scene = bpy.context.scene
arm, skin = bpy.data.objects["Arms"], bpy.data.objects["Skin"]
NU = 72                      # quads around
UPPER = 0.15                 # sleeve kept above the elbow
CUFF = 0.046                 # length of the cuff
SKIN = np.array([v.co[:] for v in skin.data.vertices])
dom = []
for v in skin.data.vertices:
    n = {skin.vertex_groups[g.group].name: g.weight for g in v.groups}
    dom.append(sum(w for k, w in n.items() if k.startswith(("upperarm", "lowerarm"))) + (1 if any(k.startswith("hand") for k in n) else 0))
dom = np.array(dom) > 0.3

def smooth(x, a, b): t = min(1, max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t)

def build(side, seed):
    B = arm.data.bones; sx = 1 if side == "l" else -1
    S, E, W = (np.array(B[n + "_" + side].head_local) for n in ("upperarm", "lowerarm", "hand"))
    u, f = (E - S) / np.linalg.norm(E - S), (W - E) / np.linalg.norm(W - E); L = np.linalg.norm(W - E)
    END = L + 0.004                                           # the cuff reaches just past the wrist
    def centre(s):                                            # s: metres from the elbow, smooth bend
        k = 0.05
        if s < -k: return E + u * s
        if s > k: return E + f * s
        t = (s + k) / (2 * k); a, b = E - u * k, E + f * k
        return (1 - t) ** 2 * a + 2 * t * (1 - t) * E + t * t * b
    def axes(s):
        d = centre(s + .004) - centre(s - .004); d /= np.linalg.norm(d)
        x = np.cross(d, np.array([0, 0, 1.0])); x /= np.linalg.norm(x); return d, x, np.cross(x, d)
    own = SKIN[dom & (SKIN[:, 0] * sx > 0)]
    def radii(s):
        c = centre(min(s, L)); d, x, y = axes(min(s, L)); q = own - c; h = q @ d
        q = q[np.abs(h) < 0.014]; a = np.arctan2(q @ y, q @ x); r = np.hypot(q @ x, q @ y)
        th = np.arange(NU) * 2 * math.pi / NU
        # support radius seen from each direction: never cuts through the arm
        return np.array([max((r * np.cos(a - t)).max(), 0.02) for t in th])
    ss = np.arange(-UPPER, END - CUFF + 0.014, 0.0045)
    R = np.array([radii(s) for s in ss])
    for _ in range(6): R[1:-1] = (R[:-2] + 2 * R[1:-1] + R[2:]) / 4
    wrist = radii(L - 0.012); wrist = 0.5 * wrist + 0.5 * wrist.mean()
    th = np.arange(NU) * 2 * math.pi / NU
    co = []
    for i, s in enumerate(ss):
        ease = 0.011 + 0.007 * smooth(s, END - CUFF, END - CUFF - 0.10)
        r = R[i] * 0.6 + R[i].mean() * 0.4 + ease
        t = smooth(s, END - CUFF - 0.02, END - CUFF + 0.006)
        r = r * (1 - t) + (wrist + 0.0045) * t                # gathered into the cuff
        d, x, y = axes(s); c = centre(s)
        for k in range(NU):
            n = noise.noise(Vector((math.cos(th[k]) * 1.6, math.sin(th[k]) * 1.6, s * 38 + seed * 9.7)))
            co.append(c + (x * math.cos(th[k]) + y * math.sin(th[k])) * (r[k] + 0.0035 * n * (1 - t)))
    N = len(ss)
    faces = [(i * NU + k, i * NU + (k + 1) % NU, (i + 1) * NU + (k + 1) % NU, (i + 1) * NU + k) for i in range(N - 1) for k in range(NU)]
    me = bpy.data.meshes.new("cloth"); me.from_pydata([Vector(c) for c in co], [], faces); me.update()
    ob = bpy.data.objects.new("cloth_" + side, me); scene.collection.objects.link(ob)
    pin = ob.vertex_groups.new(name="pin")
    for i in range(N):
        s = ss[i]; w = 1.0 if i < 2 or s > END - CUFF + 0.002 else 0.0
        if w: pin.add([i * NU + k for k in range(NU)], w, "REPLACE")
    m = ob.modifiers.new("Cloth", "CLOTH"); c = m.settings
    c.quality = 10; c.mass = 0.35; c.tension_stiffness = c.compression_stiffness = 22; c.shear_stiffness = 9
    c.bending_stiffness = 4; c.tension_damping = c.compression_damping = c.shear_damping = 12; c.bending_damping = 1.5; c.air_damping = 3
    c.vertex_group_mass = "pin"; c.shrink_min = -0.13; c.shrink_max = -0.07
    q = m.collision_settings; q.use_collision = True; q.distance_min = 0.003; q.use_self_collision = True; q.self_distance_min = 0.0025; q.collision_quality = 4
    m.point_cache.frame_start, m.point_cache.frame_end = 1, 70
    return ob, dict(ss=ss, N=N, END=END, centre=centre, axes=axes, wrist=wrist, th=th, L=L)

for m in list(skin.modifiers): m.show_viewport = False
col = skin.modifiers.new("Collision", "COLLISION"); skin.collision.thickness_outer = 0.002; skin.collision.cloth_friction = 8
made = {s: build(s, i + 1) for i, s in enumerate("lr")}
for fr in range(1, 71): scene.frame_set(fr)
dg = bpy.context.evaluated_depsgraph_get()

V, F, UV, FAB, WG = [], [], [], [], []       # vertices, faces, atlas uv and fabric uv per corner, weight of the lower arm
def grid(rows, vs, fabs, u0, weights, around):
    """Adds a tube of rows x NU vertices; vs is the atlas v of every row, fabs its length along the cloth."""
    b = len(V); n = len(rows)
    for r, w in zip(rows, weights): V.extend(Vector(p) for p in r); WG.extend([w] * NU)
    for i in range(n - 1):
        for k in range(NU):
            k2 = (k + 1) % NU
            F.append((b + i * NU + k, b + i * NU + k2, b + (i + 1) * NU + k2, b + (i + 1) * NU + k))
            for kk, ii in ((k, i), (k + 1, i), (k + 1, i + 1), (k, i + 1)):
                UV.append((u0 + 0.004 + 0.492 * kk / NU, vs[ii])); FAB.append((around * kk / NU, fabs[ii]))

for n, side in enumerate("lr"):
    ob, g = made[side]; e = ob.evaluated_get(dg).to_mesh()
    P = np.array([v.co[:] for v in e.vertices]).reshape(g["N"], NU, 3); ob.evaluated_get(dg).to_mesh_clear()
    step = np.linalg.norm(np.diff(P, axis=0), axis=2).mean(1); arc = np.concatenate([[0], np.cumsum(step)])
    END, C, AX, wr, th = g["END"], g["centre"], g["axes"], g["wrist"], g["th"]
    # Cuff profile: distance from its end and height over the wrist, outside first, then the lining.
    prof = [(-.0460, .0036), (-.0463, .0060), (-.0455, .0074), (-.0436, .0078), (-.0420, .0071), (-.0405, .0078), (-.036, .0080), (-.030, .0078), (-.023, .0077),
            (-.016, .0078), (-.010, .0080), (-.0062, .0079), (-.0048, .0071), (-.0034, .0078), (-.0014, .0075), (-.0002, .0062), (-.0004, .0046), (-.0022, .0036), (-.010, .0032), (-.022, .0030), (-.036, .0028)]
    rows = []
    for a, h in prof:
        s = END + a; d, x, y = AX(min(s, g["L"] - .006)); c = C(g["L"] - .006) + d * (s - g["L"] + .006) if s > g["L"] - .006 else C(s)
        wob = [0.0012 * noise.noise(Vector((math.cos(t) * 1.3 + n * 7, math.sin(t) * 1.3, s * 22))) for t in th]
        rows.append([c + (x * math.cos(t) + y * math.sin(t)) * (wr[k] + h + wob[k]) for k, t in enumerate(th)])
    carc = np.concatenate([[0], np.cumsum([math.dist(prof[i], prof[i + 1]) for i in range(len(prof) - 1)])])
    total = arc[-1] + carc[-1] + 0.01; scale = 0.992 / total
    print(side, "sleeve", round(float(arc[-1]), 3), "m along the cloth, atlas", round(scale, 3), "per metre, mean fold depth",
          round(float(np.abs(np.linalg.norm(P - P.mean(1, keepdims=True), axis=2) - np.linalg.norm(P - P.mean(1, keepdims=True), axis=2).mean(1, keepdims=True)).mean() * 1000), 2), "mm")
    ws = [smooth(s, -0.05, 0.05) for s in g["ss"]]
    grid(P, [0.004 + a * scale for a in arc], arc, 0.5 * n, ws, 0.30)
    o = arc[-1] + 0.006
    grid(np.array(rows), [0.004 + (o + a) * scale for a in carc], [o + a for a in carc], 0.5 * n, [1.0] * len(rows), 0.21)
    bpy.data.objects.remove(ob)

me = bpy.data.meshes.new("Sleeves"); me.from_pydata(V, [], F)
for name, data in (("UVMap", UV), ("Fabric", FAB)):
    l = me.uv_layers.new(name=name)
    for i, t in enumerate(data): l.data[i].uv = t
for p in me.polygons: p.use_smooth = True
me.update()
o = bpy.data.objects.new("Sleeves", me); scene.collection.objects.link(o); o.parent = arm
half = len(V) // 2
for side, rng in (("l", range(half)), ("r", range(half, len(V)))):
    up, lo = o.vertex_groups.new(name="upperarm_" + side), o.vertex_groups.new(name="lowerarm_" + side)
    for i in rng:
        if WG[i] > 0: lo.add([i], WG[i], "REPLACE")
        if WG[i] < 1: up.add([i], 1 - WG[i], "REPLACE")
import bmesh
bm = bmesh.new(); bm.from_mesh(me)
# outward normals: compare with the direction from the arm's axis on the first rings
c = sum((V[k] for k in range(NU)), Vector()) / NU
if bm.faces[:] and (bm.faces.ensure_lookup_table() or True) and bm.faces[0].normal.dot(bm.faces[0].calc_center_median() - c) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
bm.to_mesh(me); bm.free()
o.modifiers.new("Armature", "ARMATURE").object = arm
skin.modifiers.remove(skin.modifiers["Collision"])
for m in list(skin.modifiers): m.show_viewport = True
scene.frame_set(1)
print("sleeves", len(F), "quads")
bpy.ops.wm.save_as_mainfile(filepath=A["out"])
