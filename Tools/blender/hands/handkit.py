# Shared by the first-person arm scripts: the pistol in the arms' space, distance fields, the finger
# rig in numpy and a small optimiser that closes a hand around whatever the field describes.
import bpy, math, os, sys
import numpy as np
from mathutils import Vector, Matrix, Euler
from mathutils.bvhtree import BVHTree

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../.."))
PISTOL = ROOT + "/Assets/_Project/Models/Weapons/Pistol_Umplix/"
FINGERS = ("thumb", "index", "middle", "ring", "pinky")
JOINTS = [f"{f}_0{i}" for f in FINGERS for i in (1, 2, 3)]

def load_pistol():
    """The game's pistol turned from its own axes (muzzle +X) to the arms' (muzzle -Y). Returns its parts."""
    before = set(bpy.data.objects)
    bpy.ops.wm.fbx_import(filepath=PISTOL + "Pistol_Frame.fbx")
    bpy.context.view_layer.update()
    parts = [o for o in bpy.data.objects if o not in before]
    for o in parts:
        if o.parent is None: o.matrix_world = Matrix.Rotation(-math.pi / 2, 4, "Z") @ o.matrix_world
    bpy.context.view_layer.update()
    return [o for o in parts if o.type == "MESH"]

def world_tris(objects):
    dg = bpy.context.evaluated_depsgraph_get(); out = []
    for o in objects:
        e = o.evaluated_get(dg); me = e.to_mesh(); me.calc_loop_triangles()
        v = np.array([o.matrix_world @ p.co for p in me.vertices]); t = np.array([p.vertices[:] for p in me.loop_triangles])
        out.append(v[t]); e.to_mesh_clear()
    return out

class Field:
    """Signed distance on a grid; inside is negative. Each part counts by its own winding number."""
    def __init__(self, parts, lo, hi, step=0.002):
        self.lo, self.step = np.array(lo, float), step
        n = np.ceil((np.array(hi) - self.lo) / step).astype(int) + 1
        g = np.stack(np.meshgrid(*[np.arange(k) for k in n], indexing="ij"), -1).reshape(-1, 3) * step + self.lo
        tris = np.concatenate(parts)
        bvh = BVHTree.FromPolygons([Vector(p) for p in tris.reshape(-1, 3)], [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(tris))])
        d = np.array([bvh.find_nearest(p)[3] for p in g])
        near = np.where(d < 0.02)[0]; inside = np.zeros(len(near), bool)
        for part in parts:
            for c in range(0, len(near), 4000):
                p = g[near[c:c + 4000]][:, None, :]
                a, b, e = part[None, :, 0] - p, part[None, :, 1] - p, part[None, :, 2] - p
                la, lb, le = (np.linalg.norm(x, axis=-1) for x in (a, b, e))
                num = np.einsum("ijk,ijk->ij", a, np.cross(b, e))
                den = la * lb * le + (a * b).sum(-1) * le + (b * e).sum(-1) * la + (e * a).sum(-1) * lb
                inside[c:c + 4000] |= np.abs(np.arctan2(num, den).sum(1) / (2 * math.pi)) > 0.5
        d[near[inside]] *= -1
        self.d = d.reshape(n); self.n = n
    def __call__(self, p):
        q = np.clip((p - self.lo) / self.step, 0, self.n - 1.001); i = q.astype(int); f = q - i
        x, y, z = i[:, 0], i[:, 1], i[:, 2]; fx, fy, fz = f[:, 0], f[:, 1], f[:, 2]; d = self.d
        c = lambda a, b: (d[x + a, y + b, z] * (1 - fz) + d[x + a, y + b, z + 1] * fz)
        return (c(0, 0) * (1 - fy) + c(0, 1) * fy) * (1 - fx) + (c(1, 0) * (1 - fy) + c(1, 1) * fy) * fx

def rot(flex, spread=0, twist=0):
    """Local rotation of a finger bone in degrees: flex closes it, spread swings it towards the local +X."""
    return (Matrix.Rotation(math.radians(-spread), 3, "Z") @ Matrix.Rotation(math.radians(-flex), 3, "X") @ Matrix.Rotation(math.radians(twist), 3, "Y"))

class Hand:
    """One hand: hand bone plus fifteen finger bones, linear blend skinning of its skin vertices."""
    def __init__(self, arm, skin, side):
        self.side, self.arm = side, arm
        self.names = ["hand_" + side] + [f"{j}_{side}" for j in JOINTS]
        B = arm.data.bones
        rest = {n: np.array(B[n].matrix_local) for n in self.names}
        self.parent = [0] + [0 if i % 3 == 0 else i for i in range(15)]
        self.local = [np.eye(4)] + [np.linalg.inv(rest[self.names[self.parent[i]]]) @ rest[self.names[i]] for i in range(1, 16)]
        self.length = np.array([B[n].length for n in self.names])
        gi = {skin.vertex_groups[n].index: k for k, n in enumerate(self.names)}
        ids, W = [], []
        for v in skin.data.vertices:
            w = np.zeros(16)
            for g in v.groups:
                if g.group in gi: w[gi[g.group]] = g.weight
            if w.sum() > 0.6: ids.append(v.index); W.append(w / w.sum())
        self.ids, self.W = np.array(ids), np.array(W)
        co = np.array([skin.data.vertices[i].co[:] + (1,) for i in ids]); no = np.array([skin.data.vertices[i].normal[:] for i in ids])
        inv = [np.linalg.inv(rest[n]) for n in self.names]
        self.bound = np.stack([co @ m.T for m in inv], 1)                    # vertex in every bone's space
        self.V = self.bound[..., :3] * self.W[..., None]
        self.main = self.W.argmax(1)
        self.nl = np.stack([no @ m[:3, :3].T for m in inv], 1)[np.arange(len(ids)), self.main]
        self.bl = self.bound[np.arange(len(ids)), self.main, :3]
        # Pads: the palm side of a phalanx.
        self.pad = {}
        for i in range(1, 16):
            s = (self.main == i) & (self.nl[:, 2] < -0.75) & (self.bl[:, 1] > 0.25 * self.length[i])
            self.pad[self.names[i][:-2]] = np.where(s)[0]
    def fk(self, base, R):
        G = [base]
        for i in range(1, 16):
            m = np.eye(4); m[:3, :3] = R[i - 1]
            G.append(G[self.parent[i]] @ self.local[i] @ m)
        return np.array(G)
    def verts(self, G):
        return np.einsum("bij,vbj->vi", G[:, :3, :3], self.V) + self.W @ G[:, :3, 3]

def cma(f, x0, sigma, iters, pop=None, seed=1, log=None):
    """Plain CMA-ES; x is scaled so that one unit of sigma suits every parameter."""
    r = np.random.default_rng(seed); n = len(x0); lam = pop or 4 + int(3 * math.log(n)) + 4; mu = lam // 2
    w = np.log(mu + .5) - np.log(np.arange(1, mu + 1)); w /= w.sum(); me = 1 / (w ** 2).sum()
    cc = (4 + me / n) / (n + 4 + 2 * me / n); cs = (me + 2) / (n + me + 5); c1 = 2 / ((n + 1.3) ** 2 + me)
    cm = min(1 - c1, 2 * (me - 2 + 1 / me) / ((n + 2) ** 2 + me)); ds = 1 + cs + 2 * max(0, math.sqrt((me - 1) / (n + 1)) - 1)
    chi = math.sqrt(n) * (1 - 1 / (4 * n) + 1 / (21 * n * n)); m = np.array(x0, float); C = np.eye(n); pc = ps = np.zeros(n)
    B, D = np.eye(n), np.ones(n); best = (f(m), m.copy())
    for t in range(iters):
        z = r.standard_normal((lam, n)); y = z * D @ B.T; X = m + sigma * y
        F = np.array([f(x) for x in X]); o = F.argsort()
        if F[o[0]] < best[0]: best = (F[o[0]], X[o[0]].copy())
        yw = w @ y[o[:mu]]; m = m + sigma * yw
        ps = (1 - cs) * ps + math.sqrt(cs * (2 - cs) * me) * (B @ ((B.T @ yw) / D))
        hs = np.linalg.norm(ps) / math.sqrt(1 - (1 - cs) ** (2 * (t + 1))) / chi < 1.4 + 2 / (n + 1)
        pc = (1 - cc) * pc + hs * math.sqrt(cc * (2 - cc) * me) * yw
        C = (1 - c1 - cm) * C + c1 * np.outer(pc, pc) + cm * (y[o[:mu]].T * w) @ y[o[:mu]]
        sigma *= math.exp((cs / ds) * (np.linalg.norm(ps) / chi - 1))
        if t % 10 == 0: e, B = np.linalg.eigh((C + C.T) / 2); D = np.sqrt(np.maximum(e, 1e-14))
        if log and t % log == 0: print(f"  {t}: {best[0]:.3f} sigma {sigma:.3f}", flush=True)
    return best

def frame(along, back):
    """Hand orientation: fingers along one direction, back of the hand facing another."""
    y = Vector(along).normalized(); z = Vector(back); z = (z - y * z.dot(y)).normalized(); x = y.cross(z)
    return np.array(Matrix((x, y, z)).transposed())

def axis(v):
    v = Vector(v); a = v.length
    return np.array(Matrix.Rotation(a, 3, v / a)) if a > 1e-9 else np.eye(3)
