# First-person arms, step 2: closes both hands on the pistol and writes the joint rotations.
#   blender -b --factory-startup --python hands_grip.py -- arms=<arms.blend> out=<grip.json> [iters=900] [only=r|l|m grip=<grip.json>]
# The right hand is fitted to the pistol, the left one to the pistol and the finished right hand.
import bpy, sys, os, json, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from handkit import *
from mathutils import Quaternion

A = dict(a.split("=", 1) for a in sys.argv[sys.argv.index("--") + 1:])
ITERS = int(A.get("iters", "900"))
bpy.ops.wm.open_mainfile(filepath=A["arms"])
arm, skin = bpy.data.objects["Arms"], bpy.data.objects["Skin"]
pistol = load_pistol()
LO, HI = (-0.06, -0.16, -0.10), (0.06, 0.08, 0.12)
gun = Field(world_tris(pistol), LO, HI)
print("pistol field", gun.d.min())

def soft(x): return float((np.maximum(0, x) ** 2).sum())
def rotations(p):
    """23 numbers in units of ten degrees: thumb 3+1+1, then for each finger flex 1-3 and spread."""
    t = p[:5] * 10; R = [rot(t[0], t[1], t[2]), rot(t[3]), rot(t[4])]
    for k in range(4):
        a = p[5 + 4 * k:9 + 4 * k] * 10; R += [rot(a[0], a[3]), rot(a[1]), rot(a[2])]
    return [np.array(r) for r in R]

def limits(p):
    c = soft(p[5:] - 10.5) + soft(-p[5:][[0, 1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 14]] + 0.1) * 4
    for k in range(4):
        a = p[5 + 4 * k:9 + 4 * k]
        c += 0.15 * (a[2] - 0.6 * a[1]) ** 2 + 0.6 * a[3] ** 2 + soft(a[2:3] - 6.5) * 2 + soft(a[0:1] - 9)
    c += 0.05 * ((p[:3]) ** 2).sum() + soft(np.abs(p[3:5]) - 5) + soft(-p[3:5] + -0.5) * 2 + soft(np.abs(p[:3]) - 4) * 2
    return c

def crowd(G):
    """Neighbouring fingers must not run through each other."""
    c = 0.0
    for a, b, d in ((2, 3, .0165), (3, 4, .016), (4, 5, .0145)):
        for j in (1, 2):
            i, k = 3 * a - 3 + j + 1, 3 * b - 3 + j + 1
            for s in (0.3, 0.9):
                pa = G[i][:3, 3] + G[i][:3, 1] * H.length[i] * s; pb = G[k][:3, 3] + G[k][:3, 1] * H.length[k] * s
                c += max(0, d - np.linalg.norm(pa - pb)) ** 2
    return c * 1e6

def solve(hand, field, start, x0, cost, seeds=(1, 2)):
    def unpack(x):
        M = np.eye(4); M[:3, :3] = axis(x[3:6] * 0.15) @ start[1]; M[:3, 3] = start[0] + x[:3] * 0.01
        return M, x[6:]
    def total(x):
        M, p = unpack(x); R = rotations(p); G = hand.fk(M, R); V = hand.verts(G); d = field(V)
        pen = (np.maximum(0, -d - 0.0012) ** 2).sum() * 1e6
        return pen * 0.6 + limits(p) + crowd(G) + cost(M, p, G, V, d) + 0.02 * (x[:6] ** 2).sum()
    best = None
    for s in seeds:
        b = cma(total, np.concatenate([np.zeros(6), x0]), 0.5, ITERS, pop=22, seed=s)
        print("  seed", s, round(b[0], 3), flush=True)
        if best is None or b[0] < best[0]: best = b
    M, p = unpack(best[1]); R = rotations(p); G = hand.fk(M, R); V = hand.verts(G); d = field(V)
    print(f" depth max {-d.min() * 1000:.1f} mm, verts deeper than 2 mm: {(d < -0.002).sum()}, pads (mm): " +
          ", ".join(f"{k} {d[v].min() * 1000:.1f}" for k, v in hand.pad.items() if len(v)))
    print(" flex", np.round(p * 10).astype(int).tolist(), "hand at", np.round(M[:3, 3], 3).tolist(), "along", np.round(M[:3, 1], 2).tolist(), "back", np.round(M[:3, 2], 2).tolist())
    return M, R, G, V

def mm(a, b): return float(((np.asarray(a) - np.asarray(b)) ** 2).sum() * 1e6)
def touch(d, hand, names, k=1.0):
    return sum(k * min(abs(np.sort(d[hand.pad[n]])[:3].mean() + 0.0005) * 1000, 12) ** 2 for n in names) * 0.12

out = {}
def keep(name, hand, M, R):
    out[name] = {"hand": M.tolist(), "rot": {n[:-2]: list(Matrix(r.tolist()).to_quaternion()) for n, r in zip(hand.names[1:], R)}}

# ---------- right hand ----------
H = right = Hand(arm, skin, "r")
tilt = math.radians(17)
start = (np.array([-0.030, 0.075, 0.005]), frame((0.12, -math.cos(tilt), -math.sin(tilt)), (-1, -0.1, 0)))
x0 = np.array([0, 0, 0, 1.0, 1.0] + [2.5, 3, 1.5, 0] + [6, 7, 4, 0] * 3, float)
web = np.where((right.main <= 4) & (right.nl[:, 2] > -2))[0]
palm = np.where((right.main == 0) & (right.nl[:, 2] < -0.4))[0]
def cost_right(M, p, G, V, d):
    c = touch(d, right, ("middle_02", "middle_03", "ring_02", "ring_03", "pinky_02", "pinky_03", "thumb_03"))
    # The palm closes on the grip panel instead of arching over it.
    c += touch(d, right, ("middle_01", "ring_01", "pinky_01"), 0.35)
    c += (np.sort(d[palm])[:25].mean() * 1000) ** 2 * 0.12
    # The web between thumb and forefinger sits right under the beavertail.
    tail = np.array([0, 0.0205, 0.036]); dist = np.linalg.norm(V[web] - tail, axis=1)
    c += np.sort(dist)[:4].mean() ** 2 * 1e6 * 0.10
    # Forefinger pad on the trigger.
    tip = V[right.pad["index_03"]].mean(0); c += mm(tip, (0.001, -0.0655, 0.032)) * 0.08
    # Middle finger right under the trigger guard.
    c += (G[8][2, 3] - 0.006) ** 2 * 1e6 * 0.02
    # Thumb forward along the left side of the frame, below the slide.
    end = G[3][:3, 3] + G[3][:3, 1] * right.length[3]; c += mm(end, (0.020, -0.050, 0.052)) * 0.04
    c += max(0, end[2] - 0.056) ** 2 * 1e6 * 0.1
    # Wrist nearly straight behind the pistol.
    c += 25 * max(0, 0.93 + M[1, 1] * 0 - (-M[:3, 1] @ np.array([-0.1, 0.97, 0.2]))) ** 2 * 4
    return c
t = time.time()
if A.get("only", "r") == "r" or "grip" not in A:
    M, R, G, V = solve(right, gun, start, x0, cost_right); keep("right", right, M, R)
else:
    out = json.load(open(A["grip"]))
print("right", round(time.time() - t), "s")

# ---------- left hand, around the right one ----------
if A.get("only", "l") == "l":
    r = out["right"]
    G = right.fk(np.array(r["hand"]), [np.array(Quaternion(q).to_matrix()) for q in r["rot"].values()])
    full = right.verts(G); index = {i: k for k, i in enumerate(right.ids)}
    tris = []
    skin.data.calc_loop_triangles()
    for f in skin.data.loop_triangles:
        if all(i in index for i in f.vertices): tris.append([full[index[i]] for i in f.vertices])
    both = Field(world_tris(pistol) + [np.array(tris)], LO, HI)
    H = left = Hand(arm, skin, "l")
    start = (np.array([0.052, 0.045, -0.015]), frame((-0.25, -0.85, -0.30), (0.95, -0.25, -0.1)))
    x0 = np.array([0, 0, 0, 0.5, 0.5] + [6, 5, 3, 0] * 4, float)
    knuckles = {k: G[3 * n + 2][:3, 3] for k, n in (("middle", 2), ("ring", 3), ("pinky", 4))}
    def cost_left(M, p, G2, V, d):
        c = touch(d, left, ("index_02", "index_03", "middle_02", "middle_03", "ring_02", "ring_03", "pinky_02", "pinky_03", "thumb_03"))
        # Its fingers lie over the right hand's, the forefinger under the trigger guard.
        for f, n, z in (("index", 1, 0.003), ("middle", 2, -0.014), ("ring", 3, -0.031), ("pinky", 4, -0.046)):
            tip = V[left.pad[f + "_03"]].mean(0); c += ((tip[0] + 0.022) ** 2 + (tip[2] - z) ** 2) * 1e6 * 0.012
        end = G2[3][:3, 3] + G2[3][:3, 1] * left.length[3]; c += mm(end, (0.021, -0.078, 0.042)) * 0.03
        # The heel of the palm fills the free part of the left grip panel.
        heel = np.sort(d[(left.main == 0) & (left.nl[:, 2] < -0.5)])[:8].mean(); c += (heel * 1000) ** 2 * 0.05
        c += 60 * max(0, 0.90 - (-M[:3, 1] @ np.array([0.30, 0.86, 0.40]) / 1.0)) ** 2
        return c
    M, R, G2, V = solve(left, both, start, x0, cost_left); keep("left", left, M, R)
json.dump(out, open(A["out"], "w"))

# ---------- left hand with a magazine: holding it, and pushing it home from below ----------
if A.get("only", "m") == "m":
    r = out["right"]
    def fingers(r): return [np.array(Quaternion(q).to_matrix()) for q in r["rot"].values()]
    index = {i: k for k, i in enumerate(right.ids)}; full = right.verts(right.fk(np.array(r["hand"]), fingers(r)))
    skin.data.calc_loop_triangles()
    tris = np.array([[full[index[i]] for i in f.vertices] for f in skin.data.loop_triangles if all(i in index for i in f.vertices)])
    H = left = Hand(arm, skin, "l"); palm = np.where((left.main == 0) & (left.nl[:, 2] < -0.6) & (left.bl[:, 1] > 0.02))[0]
    plate, up = np.array([0, 0.020, -0.066]), np.array([0, -0.30, 0.954])           # floor plate of the magazine and the way in
    mag = Field(world_tris([p for p in pistol if "Magazine" in p.name]), (-0.06, -0.12, -0.17), (0.06, 0.10, 0.08))
    start = (np.array([0.045, 0.070, -0.105]), frame((-0.40, -0.72, 0.56), (0.72, -0.15, -0.68)))
    def cost_hold(M, p, G, V, d):
        c = touch(d, left, ("index_03", "index_02", "middle_03", "thumb_03", "ring_03"))
        c += mm(V[left.pad["index_03"]].mean(0), (-0.001, -0.026, -0.012)) * 0.03 + mm(V[left.pad["thumb_03"]].mean(0), (0.010, 0.010, -0.018)) * 0.03
        c += mm(V[left.pad["middle_03"]].mean(0), (-0.011, -0.008, -0.030)) * 0.02 + mm(V[left.pad["ring_03"]].mean(0), (-0.011, 0.010, -0.045)) * 0.02
        return c + (np.sort(d[palm])[:10].mean() * 1000 - 4) ** 2 * 0.02 + soft(np.array([V[:, 2].max() - 0.0]) * 100) * 1.0
    M, R, _, _ = solve(left, mag, start, np.array([0, 0, 0, 1, 1] + [3, 4, 2, 0, 5, 5, 3, 0, 6, 6, 3, 0, 6, 6, 4, 0], float), cost_hold); keep("magazine", left, M, R)
    allf = Field(world_tris(pistol) + [tris], (-0.06, -0.14, -0.17), (0.06, 0.12, 0.10))
    start = (np.array([0.030, 0.085, -0.085]), frame((-0.32, -0.95, 0.10), (0.30, 0.05, -0.95)))
    def cost_push(M, p, G, V, d):
        mid = V[palm].mean(0); c = mm(mid, plate) * 0.04 + (np.sort(d[palm])[:12].mean() * 1000) ** 2 * 0.15
        return c + ((p[[5, 9, 13, 17]] - 2.5) ** 2).sum() * 0.3 + ((p[[6, 10, 14, 18]] - 3.5) ** 2).sum() * 0.3
    M, R, _, _ = solve(left, allf, start, np.array([0, 0, 0, 0.5, 0.5] + [2.5, 3.5, 2, 0] * 4, float), cost_push); keep("push", left, M, R)
    json.dump(out, open(A["out"], "w"))
