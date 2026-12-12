# Cultist in a hooded robe, skinned to the Quaternius peasant skeleton (same 65 bones, same rest pose),
# so the enemy animator and every clip keep working. Repeatable:
#   blender -b --factory-startup --python cultist_robe.py -- src=<Peasant_Male.fbx> [out=<Cultist_Male.fbx>]
#       [tex=<dir with T_Cultist*.jpg>] [anim=<UAL1_Standard.fbx>] [preview=<png>] [variant=0|1]
#
# What it builds (all from the peasant's bones and body measurements, so it fits both bodies):
#  - the peasant body cut down to head and neck, hands and wrists, and boots below the hem;
#  - an ankle-length A-line robe (torso from the body's shirt weights, skirt weighted by hand:
#    pelvis plus both thighs, shared smoothly across the front and back so it stretches between
#    the legs instead of tearing), wide sleeves weighted ring by ring along the arm, a rope belt
#    with hanging ends; skirt, sleeves and hood have a dark inner shell and a rim, so no hole shows;
#  - "Hood": a deep hood whose sides and brow reach past the face, with a cowl over the shoulders;
#  - "Hood_Leader": the same with a long pointed tip; "Mantle_Leader": a pale shoulder cloth.
# Materials: MI_CultistRobe (robe, sleeves, hoods), MI_CultistMantle (rope, mantle), and the
# peasant's MI_Superhero_*, MI_Eyes, MI_Hair_* (brows) and MI_Peasant (boots).
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

A = dict(a.split("=", 1) for a in sys.argv[sys.argv.index("--") + 1:])
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene; VL = bpy.context.view_layer
H = 2.1                      # UV: v = rest height / H (see cultist_textures.py)
INNER_V = 0.975              # v of the dark inside strip
TAU = 2 * math.pi

def imp(path):
    before = set(bpy.data.objects)
    bpy.ops.wm.fbx_import(filepath=path)
    VL.update()
    new = [o for o in bpy.data.objects if o not in before]
    return next(o for o in new if o.type == 'ARMATURE'), [o for o in new if o.type == 'MESH']

arm, meshes = imp(A["src"])
body = max(meshes, key=lambda o: len(o.data.vertices))
for o in meshes:
    if o is not body: bpy.data.objects.remove(o)
assert all(abs(x) < 1e-4 for x in body.matrix_world.to_translation())
BONES = {b.name: (arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local) for b in arm.data.bones}
def hd(n): return BONES[n][0]
def tl(n): return BONES[n][1]

# ---------- weights and measurements of the original body ----------
gname = {g.index: g.name for g in body.vertex_groups}
bco = [v.co.copy() for v in body.data.vertices]
bw = [{gname[g.group]: g.weight for g in v.groups if g.weight > 0} for v in body.data.vertices]
bvh = BVHTree.FromPolygons(bco, [list(p.vertices) for p in body.data.polygons])
polys = [list(p.vertices) for p in body.data.polygons]
ARMS = ('upperarm_', 'lowerarm_', 'hand_', 'index_', 'middle_', 'ring_', 'pinky_', 'thumb_')
def wsum(w, prefixes): return sum(x for n, x in w.items() if n.startswith(prefixes))
armw = [wsum(w, ARMS) for w in bw]
headw = [w.get('Head', 0) + w.get('neck_01', 0) for w in bw]

def slice_ext(z, dz=0.03):
    pts = [c for c, a in zip(bco, armw) if abs(c.z - z) < dz and a < 0.25 and abs(c.x) < 0.3]
    if not pts: return None
    xs = [abs(c.x) for c in pts]; ys = [c.y for c in pts]
    return max(xs), min(ys), max(ys)

def transfer(co):
    """Bone weights of the nearest point on the original body (barycentric over the hit polygon)."""
    loc, nrm, idx, dist = bvh.find_nearest(co)
    vs = polys[idx]
    ws = [1.0 / max((bco[i] - loc).length, 1e-4) for i in vs]
    tot = sum(ws); out = {}
    for i, k in zip(vs, ws):
        for n, x in bw[i].items(): out[n] = out.get(n, 0) + x * k / tot
    return out

def clean(w, cap_upper=1.0, no_forearm=False):
    w = dict(w)
    for n in list(w):
        if no_forearm and n.startswith(('lowerarm_', 'hand_', 'index_', 'middle_', 'ring_', 'pinky_', 'thumb_')):
            side = n[-1]; w['clavicle_' + side] = w.get('clavicle_' + side, 0) + w.pop(n) * 0.5
        elif n.startswith('upperarm_') and w[n] > cap_upper:
            side = n[-1]; extra = w[n] - cap_upper; w[n] = cap_upper
            w['clavicle_' + side] = w.get('clavicle_' + side, 0) + extra * 0.6
            w['spine_03'] = w.get('spine_03', 0) + extra * 0.4
    w = {n: x for n, x in w.items() if x > 0.01}
    tot = sum(w.values()) or 1.0
    return {n: x / tot for n, x in w.items()}

def smooth(e0, e1, x):
    t = min(max((x - e0) / (e1 - e0), 0.0), 1.0); return t * t * (3 - 2 * t)
def lerp(a, b, t): return a + (b - a) * t

# key heights
zNeck = hd('neck_01').z; zClav = hd('clavicle_l').z; zArm = hd('upperarm_l').z
zBelt = hd('spine_01').z - 0.005; zHip = hd('thigh_l').z
zHem = 0.125
hv = [c for c, w in zip(bco, headw) if w > 0.6]
hTop = max(c.z for c in hv); hMinY = min(c.y for c in hv); hMaxY = max(c.y for c in hv)
hx = max(abs(c.x) for c in hv)
front = [c for c in hv if c.y < (hMinY + hMaxY) / 2]
hChin = min(c.z for c in front)
hcy = (hMinY + hMaxY) / 2; hy = (hMaxY - hMinY) / 2
zMid = (hTop + hChin) / 2
nk = sorted(Vector((c.x, c.y - hd('neck_01').y)).length for c, w in zip(bco, bw) if w.get('neck_01', 0) > 0.5)
neckR = nk[len(nk) // 2] if nk else 0.06
shoulder = slice_ext(zArm, 0.03)
print(f"MEASURE neck z={zNeck:.3f} r={neckR:.3f} clav={zClav:.3f} arm={zArm:.3f} belt={zBelt:.3f} hip={zHip:.3f} "
      f"head top={hTop:.3f} chin={hChin:.3f} hx={hx:.3f} hy={hy:.3f} hcy={hcy:.3f} shoulder={shoulder}")

def new_obj(name):
    me = bpy.data.meshes.new(name); o = bpy.data.objects.new(name, me)
    scene.collection.objects.link(o); return o

class Part:
    """bmesh grid builder with per-vertex bone weights and per-loop UVs."""
    def __init__(self):
        self.bm = bmesh.new(); self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.w = {}            # BMVert -> weights
        self.mat = {}          # BMFace -> material name
    def vert(self, co, w):
        v = self.bm.verts.new(co); self.w[v] = w; return v
    def face(self, vs, uvs, mat):
        if len(set(vs)) < 3: return None
        pairs = []
        for v, uv in zip(vs, uvs):
            if not pairs or pairs[-1][0] is not v: pairs.append((v, uv))
        if pairs[0][0] is pairs[-1][0]: pairs.pop()
        if len(pairs) < 3: return None
        try: f = self.bm.faces.new([p[0] for p in pairs])
        except ValueError: return None
        for l, (v, uv) in zip(f.loops, pairs): l[self.uv].uv = uv
        self.mat[f] = mat; return f
    def grid(self, rows, uvrows, mat, outward):
        """rows: list of lists of BMVerts (same length); uvrows: same shape of (u, v). Quads between rows,
        each turned so its normal points along outward(centre)."""
        for r in range(len(rows) - 1):
            a, b, ua, ub = rows[r], rows[r + 1], uvrows[r], uvrows[r + 1]
            for j in range(len(a) - 1):
                f = self.face([a[j], a[j + 1], b[j + 1], b[j]], [ua[j], ua[j + 1], ub[j + 1], ub[j]], mat)
                if f is not None:
                    f.normal_update()
                    if f.normal.dot(outward(f.calc_center_median())) < 0: f.normal_flip()

    def shell(self, faces, thick, inner_mat):
        """Dark inner copy of the faces, flipped, plus a rim on every open edge."""
        faces = [f for f in faces if f.is_valid]
        self.bm.normal_update()
        verts = {v for f in faces for v in f.verts}
        inner = {}
        for v in verts:
            n = v.normal if v.normal.length > 0 else Vector((0, 0, 1))
            inner[v] = self.vert(v.co - n * thick, self.w[v])
        for f in faces:
            vs = [inner[v] for v in list(f.verts)[::-1]]
            uvs = [(l[self.uv].uv.x, INNER_V) for l in list(f.loops)[::-1]]
            self.face(vs, uvs, inner_mat)
        fs = set(faces)
        for f in faces:
            for l in f.loops:
                e = l.edge
                if sum(1 for g in e.link_faces if g in fs) == 1:
                    a, b = l.vert, l.link_loop_next.vert
                    ua, ub = l[self.uv].uv.copy(), l.link_loop_next[self.uv].uv.copy()
                    r = self.face([b, a, inner[a], inner[b]], [ub, ua, (ua.x, ua.y - 0.004), (ub.x, ub.y - 0.004)], self.mat[f])
                    if r is not None:
                        r.normal_update()
                        if r.normal.dot((a.co + b.co) / 2 - f.calc_center_median()) < 0: r.normal_flip()

    def finish(self, name, mats):
        bmesh.ops.remove_doubles(self.bm, verts=list(self.bm.verts), dist=1e-5)
        o = new_obj(name)
        for m in mats: o.data.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
        index = {m: i for i, m in enumerate(mats)}
        for f in self.bm.faces: f.material_index = index[self.mat.get(f, mats[0])]
        groups = {}
        wl = [(v, self.w.get(v)) for v in self.bm.verts]
        self.bm.to_mesh(o.data); self.bm.free()
        for i, (v, w) in enumerate(wl):
            for n, x in (w or {}).items():
                if n not in groups: groups[n] = o.vertex_groups.new(name=n)
                groups[n].add([i], x, 'REPLACE')
        for p in o.data.polygons: p.use_smooth = True
        return o

# ---------- robe: torso rows from the body, A-line skirt below the hips ----------
N = 48
def ring_pt(a, df, db, cy, z, th, ripple=0.0):
    s, c = math.sin(th), math.cos(th)
    d = df if c > 0 else db
    k = 2.0 / 2.3  # slightly boxy torso (superellipse)
    sx = math.copysign(abs(s) ** k, s); cyy = math.copysign(abs(c) ** k, c)
    r = 1 + ripple
    return Vector((a * sx * r, cy - d * cyy * r, z))

torso_z = [zNeck + 0.005, zClav + 0.012, zArm + 0.02, zArm - 0.04, zArm - 0.11, zArm - 0.19,
           lerp(zBelt, zArm - 0.19, 0.5), zBelt + 0.035, zBelt, zBelt - 0.03, zHip + 0.02]
torso = []
for i, z in enumerate(torso_z):
    if i == 0:
        a, df, db, cy = neckR + 0.024, neckR + 0.03, neckR + 0.03, hd('neck_01').y
    else:
        e = slice_ext(z, 0.025)
        mx, ylo, yhi = e
        margin = 0.022 if abs(z - zBelt) < 0.01 else 0.04
        if i == 1: mx = max(mx, neckR + 0.08)      # shoulder slope from the neck to the arm root
        if i in (2, 3): mx = max(mx, abs(hd('upperarm_l').x) + 0.02)
        a, cy = mx + margin, (ylo + yhi) / 2
        df = db = (yhi - ylo) / 2 + margin
    torso.append((z, a, df, db, cy))
# smooth widths a little (measured slices are noisy)
for _ in range(2):
    new = list(torso)
    for i in range(3, len(torso) - 1):
        if abs(torso[i][0] - zBelt) < 1e-6: continue   # keep the cinch under the rope
        new[i] = (torso[i][0],) + tuple((torso[i - 1][j] + 2 * torso[i][j] + torso[i + 1][j]) / 4 for j in (1, 2, 3)) + (torso[i][4],)
    torso = new
zh, aH, dfH, dbH, cyH = torso[-1]

robe = Part()
def skirt_weights(x, z, a):
    dd = zHip - z
    L = 0.38 * smooth(-0.03, 0.55, dd)
    sl = min(max(0.5 + 0.55 * x / a, 0.0), 1.0)
    return {'pelvis': 1 - L, 'thigh_l': L * sl, 'thigh_r': L * (1 - sl)}

rows, uvs = [], []
def add_row(pts_w_uv):
    rows.append([robe.vert(p, w) for p, w, uv in pts_w_uv]); uvs.append([uv for p, w, uv in pts_w_uv])

torso_data = []
for (z, a, df, db, cy) in torso:
    row = []
    for j in range(N + 1):
        th = TAU * j / N
        p = ring_pt(a, df, db, cy, z, th)
        w = clean(transfer(p), cap_upper=0.22, no_forearm=True)
        if z < zHip + 0.12:
            t = smooth(zHip + 0.12, zHip + 0.02, z)
            sw = skirt_weights(p.x, z, a)
            w = {n: (1 - t) * w.get(n, 0) + t * sw.get(n, 0) for n in set(w) | set(sw)}
        row.append((p, w, (j / N, z / H)))
    torso_data.append(row)
# Nearest-point transfer jumps between chest and arm at the shoulder; blur the weights over the
# ring and between rows so no single edge carries the whole jump.
for _ in range(2):
    blurred = []
    for i, row in enumerate(torso_data):
        out = []
        for j in range(N):
            acc, tot = {}, 0.0
            for ii, jj, k in ((i, j, 2.0), (i, (j - 1) % N, 1.0), (i, (j + 1) % N, 1.0),
                              (max(i - 1, 0), j, 1.0), (min(i + 1, len(torso_data) - 1), j, 1.0)):
                for n, x in torso_data[ii][jj][1].items(): acc[n] = acc.get(n, 0) + k * x
                tot += k
            out.append((row[j][0], clean({n: x / tot for n, x in acc.items()}), row[j][2]))
        out.append((row[N][0], dict(out[0][1]), row[N][2]))
        blurred.append(out)
    torso_data = blurred
for row in torso_data:
    add_row(row)
SK = 15
for i in range(1, SK + 1):
    t = i / SK
    row = []
    for j in range(N + 1):
        th = TAU * j / N
        hem = zHem + 0.018 * math.sin(2 * th + 0.4) + 0.01 * math.sin(5 * th + 1.1) - 0.025 * max(0, -math.cos(th))
        z = lerp(zh, hem, t)
        drop = zh - z
        a = aH + 0.26 * drop; df = dfH + 0.21 * drop; db = dbH + 0.22 * drop
        rip = smooth(0.0, 0.7, drop) * (0.055 * math.sin(7 * th + 0.5) + 0.035 * math.sin(12 * th + 1.7) + 0.015 * math.sin(19 * th))
        p = ring_pt(a, df, db, cyH + 0.01 * drop, z, th, rip)
        row.append((p, skirt_weights(p.x, z, a), (j / N, z / H)))
    add_row(row)
robe.grid(rows, uvs, "MI_CultistRobe", lambda c: Vector((c.x, c.y - cyH, 0)))
robe_faces = list(robe.bm.faces)

# sleeves: wide at the wrist, weighted ring by ring along the arm
sleeve_end = {}
for side, sx in (('l', 1), ('r', -1)):
    sh, el, wr = hd('upperarm_' + side), hd('lowerarm_' + side), tl('lowerarm_' + side)
    x0, x1 = abs(sh.x) - 0.065, abs(wr.x) - 0.02
    sleeve_end[side] = x1
    armr = (slice_ext(zArm, 0.03) or (0.2,))[0]
    M, K = 16, 22
    rows, uvr = [], []
    r0 = 0.06 * min(1.0, abs(sh.x) / 0.184) + 0.004
    r1 = r0 + 0.088
    length = x1 - x0
    for i in range(M + 1):
        s = i / M; x = lerp(x0, x1, s)
        y = lerp(sh.y, wr.y, s); z = lerp(sh.z, wr.z, s) - 0.012 - 0.03 * s * s
        r = lerp(r0, r1, s ** 1.5)
        w_up = smooth(abs(sh.x) - 0.1, abs(sh.x) + 0.1, x)
        w_lo = smooth(abs(el.x) - 0.12, abs(el.x) + 0.12, x)
        w = {'clavicle_' + side: (1 - w_up) * 0.6, 'spine_03': (1 - w_up) * 0.4,
             'upperarm_' + side: w_up * (1 - w_lo), 'lowerarm_' + side: w_up * w_lo}
        w = {n: v for n, v in w.items() if v > 0.005}; tot = sum(w.values()); w = {n: v / tot for n, v in w.items()}
        row, uv = [], []
        for j in range(K + 1):
            ph = TAU * j / K
            rip = 1 + s * (0.06 * math.sin(5 * ph + 0.7) + 0.03 * math.sin(9 * ph))
            p = Vector((sx * x, y + r * rip * math.sin(ph), z + r * rip * 1.06 * math.cos(ph) - 0.02 * s * (1 - math.cos(ph))))
            row.append(robe.vert(p, w)); uv.append((s * length / H + 0.6, z / H - 0.25 + 0.5 * j / K))
        rows.append(row if sx > 0 else row[::-1]); uvr.append(uv if sx > 0 else uv[::-1])
    robe.grid(rows, uvr, "MI_CultistRobe", lambda c, sh=sh, wr=wr: Vector((0, c.y - lerp(sh.y, wr.y, 0.5), c.z - sh.z + 0.01)))
sleeve_faces = [f for f in robe.bm.faces if f not in set(robe_faces)]
robe.shell(robe_faces + sleeve_faces, 0.007, "MI_CultistRobe")

# rope belt with two hanging ends
def tube(part, path, radius, wfn, mat, K=8, twist=0.0):
    rows, uvr = [], []
    total = 0.0
    for i, p in enumerate(path):
        if i: total += (p - path[i - 1]).length
        t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        n = t.cross(Vector((0, 0, 1))); n = n.normalized() if n.length > 1e-4 else Vector((1, 0, 0))
        b = t.cross(n).normalized()
        row, uv = [], []
        for j in range(K + 1):
            ph = TAU * j / K + twist * total
            row.append(part.vert(p + (n * math.cos(ph) + b * math.sin(ph)) * radius, wfn(p)))
            uv.append((total / H * 3, p.z / H - 0.25 + 0.5 * j / K))
        rows.append(row); uvr.append(uv)
    def out(c):
        q = min(path, key=lambda p: (p - c).length_squared); return c - q
    part.grid(rows, uvr, mat, out)

zb, ab, dfb, dbb, cyb = next(t for t in torso if abs(t[0] - zBelt) < 1e-6)
belt_path = [ring_pt(ab + 0.012, dfb + 0.012, dbb + 0.012, cyb, zb, TAU * j / 64) for j in range(65)]
belt_w = lambda p: clean(transfer(p), cap_upper=0.0, no_forearm=True)
rope_w = lambda p: {n: (0.8 if n == 'pelvis' else 0.2) * x for n, x in skirt_weights(p.x, zHip - 0.5, aH).items() if n != 'pelvis'} | {'pelvis': 0.8 + 0.2 * skirt_weights(p.x, zHip - 0.5, aH)['pelvis']}
tube(robe, belt_path, 0.011, belt_w, "MI_CultistMantle", K=7, twist=40)
tube(robe, [ring_pt(ab + 0.03, dfb + 0.03, dbb + 0.03, cyb, zb - 0.01, 0.3) + Vector((0.0, 0, 0)) * 0] +
     [ring_pt(ab + 0.03, dfb + 0.03, dbb + 0.03, cyb, zb - 0.01, 0.3) + Vector((0.012 * k, -0.006 * k - 0.001 * k * k, -0.07 * k)) for k in range(1, 6)],
     0.011, rope_w, "MI_CultistMantle", K=7, twist=40)
tube(robe, [ring_pt(ab + 0.03, dfb + 0.03, dbb + 0.03, cyb, zb - 0.01, 0.45) + Vector((0.015 * k, -0.005 * k - 0.001 * k * k, -0.06 * k)) for k in range(0, 5)],
     0.010, rope_w, "MI_CultistMantle", K=7, twist=40)
robe_obj = robe.finish("RobeParts", ["MI_CultistRobe", "MI_CultistMantle"])

# ---------- hoods and the leader's mantle ----------
# Rows are (z front/back, z side, rx, ry front, ry back, y centre); z between them goes with sin^2 of the angle.
# In the T-pose rest the cowl is a flat collar over the shoulders, clear of the sleeves; its sides lean on the
# upper arms (weight capped at 0.3), so with the arms down they fold over the shoulder, and front and back hang.
sh_a = shoulder[0] if shoulder else 0.18
upper = [t for t in torso if t[0] >= zArm - 0.21]
dmax = max(max(t[2], t[3]) for t in upper[1:])
ysp3 = hd('spine_03').y
def cowl_rows(e, scapular=0.0):
    return [(zNeck - 0.01, zNeck - 0.01 + e * 0.6, neckR + 0.055 + e, neckR + 0.07 + e, neckR + 0.06 + e, hd('neck_01').y),
            (zArm + 0.04, zArm + 0.09 + e * 0.6, sh_a + e, dmax + 0.03 + e, dmax + 0.03 + e, ysp3),
            (zArm - 0.06, zArm + 0.082 + e * 0.6, sh_a + 0.08 + e, dmax + 0.045 + e, dmax + 0.045 + e, ysp3),
            (zArm - 0.19 - scapular, zArm + 0.075 + e * 0.6, sh_a + 0.105 + e, dmax + 0.055 + e, dmax + 0.06 + e, ysp3)]

def catmull(prof, n=3):
    dense = []
    for i in range(len(prof) - 1):
        p0, p1, p2, p3 = prof[max(i - 1, 0)], prof[i], prof[i + 1], prof[min(i + 2, len(prof) - 1)]
        for k in range(n):
            t = k / n
            dense.append(tuple(0.5 * ((2 * p1[j]) + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t * t
                                      + (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t ** 3) for j in range(len(p1))))
    dense.append(prof[-1])
    return dense

def outward(c):
    return c - (Vector((0, hcy, zMid)) if c.z > hChin + 0.01 else Vector((0, ysp3, zArm - 0.35)))

def hood_w(p, z):
    w = transfer(p)
    hwt = smooth(hChin - 0.04, hChin + 0.03, z)
    return clean({n: (1 - hwt) * w.get(n, 0) + (hwt if n == 'Head' else 0) for n in set(w) | {'Head'}}, cap_upper=0.2, no_forearm=True)

def hood(name, leader):
    part = Part()
    def r(z, rx, ryf, ryb, yc): return (z, z, rx, ryf, ryb, yc)
    if leader:   # long point, leaning back
        top = [r(hTop + 0.27, 0.004, 0.004, 0.004, hcy + 0.2), r(hTop + 0.19, 0.03, 0.03, 0.03, hcy + 0.13),
               r(hTop + 0.11, 0.06, 0.065, 0.065, hcy + 0.075), r(hTop + 0.045, hx * 0.95, hy * 0.95, hy * 0.95, hcy + 0.03)]
    else:
        top = [r(hTop + 0.05, 0.004, 0.004, 0.004, hcy + 0.025), r(hTop + 0.035, hx * 0.6, hy * 0.65, hy * 0.65, hcy + 0.02)]
    head = [r(hTop - 0.015, hx + 0.055, hy + 0.07, hy + 0.065, hcy + 0.01),
            r(zMid + 0.06, hx + 0.07, hy + 0.085, hy + 0.075, hcy),
            r(zMid - 0.01, hx + 0.075, hy + 0.085, hy + 0.075, hcy),
            r(hChin + 0.02, hx + 0.06, hy + 0.065, hy + 0.06, hcy + 0.01)]
    dense = catmull(top + head + cowl_rows(0.0))
    zlo, zhi = hChin - 0.05, zMid + 0.035
    K = 34
    rows, uvr = [], []
    for (zf, zs, rx, ryf, ryb, yc) in dense:
        op = math.radians(36) * (max(0.0, math.sin(math.pi * (zf - zlo) / (zhi - zlo))) ** 0.55 if zlo < zf < zhi else 0.0)
        brow = smooth(zhi - 0.01, zhi + 0.03, zf) * (1 - smooth(zhi + 0.05, zhi + 0.14, zf))
        row, uv = [], []
        for j in range(K + 1):
            ph = op + (TAU - 2 * op) * j / K
            s, c = math.sin(ph), math.cos(ph)
            z = zf + (zs - zf) * s * s
            p = Vector((rx * s, yc - (ryf if c > 0 else ryb) * c, z))
            if c > 0:
                edge = math.exp(-((ph - op) / 0.5) ** 2) + math.exp(-((TAU - op - ph) / 0.5) ** 2) if op > 0 else 0.0
                p.y -= 0.14 * min(edge, 1.0) * c                              # sides reach past the face
                p.z -= 0.05 * min(edge, 1.0) * (1 - smooth(hChin, zMid, zf))  # cheek flaps hang below the chin
                p.y -= 0.11 * brow * c ** 2; p.z -= 0.045 * brow * c ** 2     # brow overhang
            if zf < zArm - 0.1:                                              # ragged lower edge of the cowl
                p.z += (0.012 * math.sin(3 * ph + 0.6) + 0.008 * math.sin(7 * ph)) * c * c
            row.append(part.vert(p, hood_w(p, zf))); uv.append((0.5 * j / K, z / H))
        rows.append(row); uvr.append(uv)
    part.grid(rows, uvr, "MI_CultistRobe", outward)
    part.shell(list(part.bm.faces), 0.006, "MI_CultistRobe")
    return part.finish(name, ["MI_CultistRobe"])

def mantle(name):
    """The leader's pale shoulder cloth: the cowl's shape a little larger, front and back panels longer."""
    part = Part()
    dense = catmull(cowl_rows(0.02, scapular=0.12))
    K = 48; rows, uvr = [], []
    for (zf, zs, rx, ryf, ryb, yc) in dense:
        row, uv = [], []
        for j in range(K + 1):
            ph = TAU * j / K; s, c = math.sin(ph), math.cos(ph)
            z = zf + (zs - zf) * s * s
            if zf < zArm - 0.25: z += 0.012 * math.sin(5 * ph + 0.3) * c * c
            p = Vector((rx * s, yc - (ryf if c > 0 else ryb) * c, z))
            row.append(part.vert(p, hood_w(p, zf))); uv.append((j / K, z / H))
        rows.append(row); uvr.append(uv)
    part.grid(rows, uvr, "MI_CultistMantle", outward)
    part.shell(list(part.bm.faces), 0.006, "MI_CultistMantle")
    return part.finish(name, ["MI_CultistMantle"])

hood_obj = hood("Hood", False)
lead_obj = hood("Hood_Leader", True)
mant_obj = mantle("Mantle_Leader")

# ---------- cut the body: head and neck, hands and wrists, boots ----------
bm = bmesh.new(); bm.from_mesh(body.data)
dl = bm.verts.layers.deform.active
dele = []
for v in bm.verts:
    d = v[dl]; w = {gname[g]: x for g, x in d.items()}
    keep = (w.get('Head', 0) + w.get('neck_01', 0) >= 0.3
            or wsum(w, ('hand_', 'index_', 'middle_', 'ring_', 'pinky_', 'thumb_')) > 0.2
            or (wsum(w, ('lowerarm_',)) > 0.3 and abs(v.co.x) > min(sleeve_end.values()) - 0.07)
            or v.co.z < zHem + 0.09)
    if not keep: dele.append(v)
bmesh.ops.delete(bm, geom=dele, context='VERTS')
bm.to_mesh(body.data); bm.free()

# join robe parts into the body: one skinned mesh for the always-on parts
for o in (robe_obj, hood_obj, lead_obj, mant_obj):
    o.parent = arm; o.matrix_parent_inverse = Matrix.Identity(4)
    o.modifiers.new("Armature", 'ARMATURE').object = arm
with bpy.context.temp_override(active_object=body, object=body, selected_objects=[body, robe_obj], selected_editable_objects=[body, robe_obj]):
    bpy.ops.object.join()
sex = "Female" if "Female" in body.name else "Male"
body.name = body.data.name = "Cultist_" + sex
parts = [body, hood_obj, lead_obj, mant_obj]
for o in parts:
    o.data.calc_loop_triangles()
    print(f"TRIS {o.name} {len(o.data.loop_triangles)} verts {len(o.data.vertices)} mats {[m.name for m in o.data.materials]}")
tris = {o.name: len(o.data.loop_triangles) for o in parts}
print("TOTAL follower", tris[body.name] + tris["Hood"], "leader", tris[body.name] + tris["Hood_Leader"] + tris["Mantle_Leader"])

# ---------- preview materials and control renders ----------
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
QP = os.path.join(ROOT, "Assets/_Project/Models/Characters/QuaterniusPeasant/Textures/")
def mat_image(name, path, mult=1.0, rough=0.9, normal=None):
    m = bpy.data.materials.get(name)
    if m is None or not path or not os.path.exists(path): return
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface']); bsdf.inputs['Roughness'].default_value = rough
    ti = nt.nodes.new('ShaderNodeTexImage'); ti.image = bpy.data.images.load(path, check_existing=True)
    mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
    mix.inputs['Factor'].default_value = 1.0; mix.inputs[7].default_value = (mult, mult, mult, 1)
    nt.links.new(ti.outputs['Color'], mix.inputs[6]); nt.links.new(mix.outputs[2], bsdf.inputs['Base Color'])
    if normal and os.path.exists(normal):
        tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = bpy.data.images.load(normal, check_existing=True)
        tn.image.colorspace_settings.name = 'Non-Color'
        nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(tn.outputs['Color'], nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])

def walk_stats(label):
    """Edge stretch of the robe in the current pose against rest, per region, with the worst spots."""
    dg = bpy.context.evaluated_depsgraph_get()
    ev = body.evaluated_get(dg).to_mesh()
    me = body.data
    def region(c):
        if c.z < zHip - 0.02: return "skirt"
        if abs(c.x) > 0.27: return "sleeve"
        if c.z > zArm - 0.2 and abs(c.x) > 0.12: return "shoulder"
        return "torso"
    stats = {}
    for p in me.polygons:
        if me.materials[p.material_index].name != "MI_CultistRobe": continue
        vs = list(p.vertices)
        for a, b in zip(vs, vs[1:] + vs[:1]):
            r0 = (me.vertices[a].co - me.vertices[b].co).length
            if r0 > 1e-4:
                mid = (me.vertices[a].co + me.vertices[b].co) / 2
                stats.setdefault(region(mid), []).append(((ev.vertices[a].co - ev.vertices[b].co).length / r0, mid))
    body.evaluated_get(dg).to_mesh_clear()
    toe = (arm.matrix_world @ arm.pose.bones['ball_l'].head) - (arm.matrix_world @ arm.pose.bones['foot_l'].head)
    out = []
    for k, v in sorted(stats.items()):
        v.sort(key=lambda t: t[0]); r = [t[0] for t in v]
        w = v[-1][1]
        out.append(f"{k} max {r[-1]:.2f} p99 {r[int(len(r) * .99)]:.2f} p1 {r[int(len(r) * .01)]:.2f} at ({w.x:.2f},{w.y:.2f},{w.z:.2f})")
    print(f"STRETCH {label} toe.y={toe.y:+.2f}: " + " | ".join(out))

if A.get("preview") or A.get("anim"):
    tex = A.get("tex", "")
    variant = A.get("variant", "0")
    mat_image("MI_CultistRobe", os.path.join(tex, f"T_CultistRobe{variant}.jpg"), 1.0, 0.95, os.path.join(tex, "T_CultistRobe_Normal.png"))
    mat_image("MI_CultistMantle", os.path.join(tex, "T_CultistMantle.jpg"), 1.0, 0.95, os.path.join(tex, "T_CultistMantle_Normal.png"))
    skin = "T_Superhero_Male_Ligh.png" if sex == "Male" else "T_Superhero_Female_Light_BaseColor.png"
    mat_image("MI_Superhero_" + sex, QP + skin, 0.18, 0.7)
    mat_image("MI_Peasant", QP + "T_Peasant_BaseColor.png", 0.16, 0.8)
    mat_image("MI_Eyes", QP + "T_Eye_Brown.png", 0.4, 0.3)
    poses = {}
    if A.get("anim"):
        a2, m2 = imp(A["anim"])
        for o in m2: bpy.data.objects.remove(o)
        acts = {a.name.split("|")[-1]: a for a in bpy.data.actions}
        bpy.data.objects.remove(a2)
        arm.animation_data_create()
        def use(name, frame):
            act = acts[name]; arm.animation_data.action = act
            if hasattr(arm.animation_data, "action_slot") and act.slots: arm.animation_data.action_slot = act.slots[0]
            scene.frame_set(frame); VL.update()
        # widest stride of the walk
        best = (0, 1)
        for f in range(1, 41, 2):
            use("Walk_Loop", f)
            gap = abs((arm.matrix_world @ arm.pose.bones['foot_l'].head).y - (arm.matrix_world @ arm.pose.bones['foot_r'].head).y)
            best = max(best, (gap, f))
        poses = {"walk": ("Walk_Loop", best[1]), "idle": ("Idle_Loop", 1), "jog": ("Jog_Fwd_Loop", 8), "death": ("Death01", 60)}
        for k, (n, f) in poses.items():
            use(n, f); walk_stats(f"{k} {n}@{f}")
    if A.get("preview"):
        try: scene.render.engine = 'BLENDER_EEVEE'
        except TypeError: scene.render.engine = 'BLENDER_EEVEE_NEXT'
        w = bpy.data.worlds.new("w"); w.use_nodes = True
        w.node_tree.nodes["Background"].inputs[0].default_value = (0.008, 0.008, 0.01, 1); scene.world = w
        ld = bpy.data.lights.new("key", 'SUN'); ld.energy = 4.5; ld.angle = math.radians(1.5)
        key = bpy.data.objects.new("key", ld); scene.collection.objects.link(key)
        cd = bpy.data.cameras.new("cam"); cd.type = 'ORTHO'; cd.ortho_scale = 2.3
        cam = bpy.data.objects.new("cam", cd); scene.collection.objects.link(cam); scene.camera = cam
        scene.render.resolution_x, scene.render.resolution_y = 400, 600
        scene.render.film_transparent = False
        shots = [("walk", 0, False), ("walk", 90, False), ("walk", 35, False), ("idle", 35, True), ("jog", -40, True)]
        import numpy as np
        sheet = np.zeros((600, 400 * len(shots), 4), np.float32)
        for i, (pose, yaw, leader) in enumerate(shots):
            if poses:
                n, f = poses[pose]; arm.animation_data.action = acts[n]
                if hasattr(arm.animation_data, "action_slot") and acts[n].slots: arm.animation_data.action_slot = acts[n].slots[0]
                scene.frame_set(f)
            hood_obj.hide_render = leader; lead_obj.hide_render = not leader; mant_obj.hide_render = not leader
            ang = math.radians(yaw + (180 if poses else 0))
            cam.location = Vector((math.sin(ang) * 6, -math.cos(ang) * 6, 1.0)); cam.rotation_euler = (math.radians(90), 0, ang)
            la = ang + math.radians(-40)
            key.rotation_euler = (math.radians(55), 0, la)
            path = A["preview"] + f"_{i}.png"
            scene.render.filepath = path; bpy.ops.render.render(write_still=True)
            img = bpy.data.images.load(path); px = np.empty(400 * 600 * 4, np.float32); img.pixels.foreach_get(px)
            sheet[:, 400 * i:400 * (i + 1)] = px.reshape(600, 400, 4)
        out = bpy.data.images.new("sheet", 400 * len(shots), 600); out.pixels.foreach_set(sheet.ravel())
        out.filepath_raw = A["preview"] + ".png"; out.file_format = 'PNG'; out.save()
        print("PREVIEW", A["preview"] + ".png")
    if arm.animation_data: arm.animation_data.action = None
    for b in arm.pose.bones: b.matrix_basis = Matrix.Identity(4)
    VL.update()

if A.get("out"):
    arm.name = "Armature"; arm.data.name = "Armature"
    for o in parts: o.hide_render = False
    with bpy.context.temp_override(selected_objects=[arm] + parts, active_object=arm, object=arm):
        bpy.ops.export_scene.fbx(filepath=A["out"], use_selection=True, object_types={'ARMATURE', 'MESH'},
            apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', add_leaf_bones=False,
            bake_anim=False, path_mode='STRIP', use_armature_deform_only=False, mesh_smooth_type='FACE')
    print("EXPORTED", A["out"], os.path.getsize(A["out"]))
