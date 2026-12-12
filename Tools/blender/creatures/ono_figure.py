"""Ono, the veiled figure: the raw TRELLIS.2 shape made into a game asset.

Input: AgentScripts/trellis_raw/ono.ply (git-ignored, about 2 million triangles, height 1,
Z up, front towards -Y), generated locally with TRELLIS.2 from Tools/trellis/inputs/ono.png.
The raw mesh is a thin, hollow, leaky double shell (the cloth has an inside and an outside
and no bottom), covered with horizontal voxel steps one 512th of its height apart.

1. Shape. Only the largest connected island is kept (loose fragments go). Its surface is
   sampled densely, the head is tilted a little sideways (the reference picture has it; the
   generator only bowed it forward), and the outer surface is read into a range map round a
   vertical axis that follows the centre of every horizontal slice: r(theta, z), the
   farthest cloth in each direction, like the well in well_ring.py. Holes are filled by
   diffusion, single spikes clipped, and the map is smoothed with a Gaussian that is narrow
   across the folds and as long as two voxel steps along the height, which removes the
   stair-stepping but keeps the vertical folds, the head and the shoulders. The result is a
   closed solid with a floor. The hem is ragged (the generator's own uneven edge plus a few
   tears); under it the cloth steps in by 3 cm to a dark inner body, so nothing is see-through.
2. Meshes. The range map becomes the high-resolution mesh (about 1.6 million triangles, the
   bake source). Collapse decimation gives LOD0 (20 000), LOD1 (6 000) and LOD2 (1 500).
   LOD0 gets Smart UV Project islands (one 1K square, no overlap); LOD1 and LOD2 are reduced
   from it and keep its UVs.
3. Textures (1K, the prop layout: <name>_diff, _nor_gl (OpenGL), _arm = AO, roughness,
   metal). A procedural material on the high mesh is baked onto LOD0: near-black coarse wool
   (vertical warp grain and slubs in the bump), wet streaks and drips running down from the
   head and shoulders (darker and glossier), dried pale dirt and dark mud at the hem, the
   inner body black. Normal map from the high mesh plus the bump; AO from the high mesh.
4. Export: Models/Props/Generated/ono_figure/ono_figure.fbx with ono_figure_LOD0..2, metres,
   pivot on the ground on the figure's axis, 2.6 m tall, front along Unity +Z (Blender -Y).

blender -b --python Tools/blender/creatures/ono_figure.py                 build and export
blender -b --python Tools/blender/creatures/ono_figure.py -- preview      also two control renders
                                                                          (540x960) to PROPS_SCRATCH
"""
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "props"))
from proplib import ROOT, SCRATCH, args, select_only, triangles  # noqa: E402

NAME = "ono_figure"
RAW = os.path.join(ROOT, "AgentScripts", "trellis_raw", "ono.ply")
OUT = os.path.join(ROOT, "Assets", "_Project", "Models", "Props", "Generated", NAME)

HEIGHT = 2.6           # metres, top of the hood to the ground
SAMPLES = 5_000_000    # points sampled on the raw surface
NZ, NT = 1040, 768     # range map: rows (2.5 mm) x directions round the axis
HEAD_TILT = 13.0       # degrees towards the figure's right (-X), head and neck only
HEM_INSET = 0.03       # how far the inner body sits behind the hem, metres
LOD_TRIS = (20000, 6000, 1500)
TEX = 1024
SEED = 7

T0 = time.time()
GRID = {}  # the range map and its frame, shared by the high mesh and the UV charts


def log(*a):
    print(f"[ono {time.time() - T0:6.1f}s]", *a, flush=True)


# ---------------------------------------------------------------- numpy helpers

def gauss(a, sigma, axis, wrap):
    if sigma <= 0:
        return a
    r = int(3 * sigma + 1)
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2)
    k /= k.sum()
    pad = [(r, r) if ax == axis else (0, 0) for ax in range(a.ndim)]
    p = np.pad(a, pad, mode="wrap" if wrap else "edge")
    n = a.shape[axis]
    out = np.zeros_like(a)
    for i, w in enumerate(k):
        out += w * np.take(p, np.arange(i, i + n), axis=axis)
    return out


def neighbours(a):
    """Up, down (clamped) and left, right (wrapped) neighbours of a (rows, cols) map."""
    up = np.vstack([a[1:], a[-1:]])
    dn = np.vstack([a[:1], a[:-1]])
    return up, dn, np.roll(a, 1, axis=1), np.roll(a, -1, axis=1)


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- 1. shape

def raw_points():
    """Largest island of the raw mesh, sampled by area; metres, ground at 0, axis-free."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.ply_import(filepath=RAW)
    ob = bpy.context.object
    me = ob.data
    nv = len(me.vertices)
    co = np.empty(nv * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3).astype(np.float64)
    me.calc_loop_triangles()
    tri = np.empty(len(me.loop_triangles) * 3, np.int32)
    me.loop_triangles.foreach_get("vertices", tri)
    tri = tri.reshape(-1, 3)

    # Connected islands by label propagation with pointer jumping.
    lab = np.arange(nv)
    e = np.concatenate([tri[:, [0, 1]], tri[:, [1, 2]], tri[:, [2, 0]]])
    for _ in range(500):
        m = np.minimum(lab[e[:, 0]], lab[e[:, 1]])
        new = lab.copy()
        np.minimum.at(new, e[:, 0], m)
        np.minimum.at(new, e[:, 1], m)
        new = new[new]
        new = new[new]
        if np.array_equal(new, lab):
            break
        lab = new
    ids, counts = np.unique(lab, return_counts=True)
    keep = ids[np.argmax(counts)]
    log(f"raw: {nv} verts, {len(tri)} tris, {len(ids)} islands, largest {counts.max()} verts, "
        f"dropped {nv - counts.max()} verts in {len(ids) - 1} fragments")
    tri = tri[lab[tri[:, 0]] == keep]
    bpy.data.objects.remove(ob)

    a, b, c = co[tri[:, 0]], co[tri[:, 1]], co[tri[:, 2]]
    area = 0.5 * np.linalg.norm(np.cross(b - a, c - a), axis=1)
    rng = np.random.default_rng(SEED)
    pick = rng.choice(len(tri), SAMPLES, p=area / area.sum())
    u, v = rng.random(SAMPLES), rng.random(SAMPLES)
    flip = u + v > 1
    u[flip], v[flip] = 1 - u[flip], 1 - v[flip]
    pts = a[pick] + (b[pick] - a[pick]) * u[:, None] + (c[pick] - a[pick]) * v[:, None]
    used = np.unique(tri)
    pts = np.vstack([pts, co[used]])
    z0, z1 = pts[:, 2].min(), pts[:, 2].max()
    pts[:, 2] -= z0
    pts *= HEIGHT / (z1 - z0)
    return pts


def tilt_head(p):
    """Bend the neck and head sideways about the front-back axis, smoothly from the neck."""
    h = p[:, 2].max()
    zn = 0.84 * h
    band = np.abs(p[:, 2] - zn) < 0.02
    px = p[band, 0].mean()
    w = smoothstep(0.80 * h, 0.90 * h, p[:, 2])
    ang = -math.radians(HEAD_TILT) * w
    dx, dz = p[:, 0] - px, p[:, 2] - zn
    q = p.copy()
    q[:, 0] = px + dx * np.cos(ang) + dz * np.sin(ang)
    q[:, 2] = zn - dx * np.sin(ang) + dz * np.cos(ang)
    q[:, 2] = np.where(w > 0, q[:, 2], p[:, 2])
    return q


def range_map(p):
    """r(row, col) of the outer cloth round a bent vertical axis; returns the map, the axis
    per row, the row heights and the per-direction hem height."""
    ztop = p[:, 2].max()
    zs = np.linspace(0.0, ztop, NZ)
    j = np.clip(np.rint(p[:, 2] / ztop * (NZ - 1)).astype(int), 0, NZ - 1)
    n = np.bincount(j, minlength=NZ).astype(float)
    cx = np.bincount(j, p[:, 0], NZ) / np.maximum(n, 1)
    cy = np.bincount(j, p[:, 1], NZ) / np.maximum(n, 1)
    has = n > 20
    idx = np.arange(NZ)
    cx = np.interp(idx, idx[has], cx[has])
    cy = np.interp(idx, idx[has], cy[has])
    cx, cy = gauss(cx, 24, 0, False), gauss(cy, 24, 0, False)

    dx, dy = p[:, 0] - cx[j], p[:, 1] - cy[j]
    th = np.arctan2(dy, dx)
    i = np.floor((th + math.pi) / (2 * math.pi) * NT).astype(int) % NT
    r = np.hypot(dx, dy)
    R = np.full((NZ, NT), -1.0)
    np.maximum.at(R, (j, i), r)
    known = R >= 0
    log(f"range map {NZ}x{NT}: {known.mean() * 100:.1f}% cells hit")

    # Hem: the lowest hit row per direction (the generator's uneven edge).
    low = np.where(known.any(0), known.argmax(0), 0)
    hem = gauss(zs[low].astype(float), 1.0, 0, True)

    # Fill holes by diffusion, starting from each row's mean.
    rowmean = np.array([R[k][known[k]].mean() if known[k].any() else np.nan for k in range(NZ)])
    rowmean = np.interp(idx, idx[~np.isnan(rowmean)], rowmean[~np.isnan(rowmean)])
    R = np.where(known, R, rowmean[:, None])
    for _ in range(300):
        up, dn, lf, rt = neighbours(R)
        R = np.where(known, R, (up + dn + lf + rt) * 0.25)

    # Clip lone spikes (strands, fragments glued to the surface) to the local median.
    up, dn, lf, rt = neighbours(R)
    med = np.median(np.stack([R, up, dn, lf, rt]), axis=0)
    spikes = R > med + 0.012
    R = np.where(spikes, med, R)
    log(f"clipped {spikes.sum()} spikes")

    # Stair steps: 1/512 of the raw height = 5 mm = 2 rows, with a weaker echo at twice
    # that. Smooth along the height over 4 rows (1 cm; both periods go), barely across the
    # folds, which run down the figure and survive.
    hf = lambda a: a - gauss(a, 12.0, 0, False)  # noqa: E731
    before = np.abs(np.fft.rfft(hf(R), axis=0)).mean(1)
    R = gauss(R, 4.0, 0, False)
    after = np.abs(np.fft.rfft(hf(R), axis=0)).mean(1)
    f5 = int(round(NZ * (zs[1] - zs[0]) / 0.0051))
    log(f"stair steps: amplitude at 5 mm {before[f5] * 1e3:.3f} -> {after[f5] * 1e3:.4f}, "
        f"at 10 mm {before[f5 // 2] * 1e3:.3f} -> {after[f5 // 2] * 1e3:.4f} (arbitrary units)")
    R = gauss(R, 0.8, 1, True)
    return R, cx, cy, zs, hem


def ragged_hem(R, zs, hem):
    """Tears in the hem and the dark inner body behind it. Returns R and the interior mask."""
    rng = np.random.default_rng(SEED + 1)
    cols = np.arange(NT)
    tear = np.zeros(NT)
    for _ in range(11):
        c = rng.integers(NT)
        wcols = rng.uniform(0.02, 0.06) / (2 * math.pi * 0.13) * NT
        hgt = rng.uniform(0.05, 0.2)
        d = np.abs((cols - c + NT / 2) % NT - NT / 2)
        tear = np.maximum(tear, hgt * np.clip(1 - d / wcols, 0, 1) ** 1.6)
    # Fine fraying along the whole edge.
    fray = np.abs(np.sin(cols * 0.9 + rng.uniform(0, 6))) * 0.012 + rng.random(NT) * 0.01
    edge = np.maximum(hem, 0.0) + tear + fray
    log(f"hem: generator edge {np.percentile(hem, 10) * 100:.1f}..{np.percentile(hem, 90) * 100:.1f} cm, "
        f"with tears up to {edge.max() * 100:.1f} cm")
    inside = zs[:, None] < edge[None, :]
    # The inner body: the cloth's radius just above the edge, stepped in.
    jedge = np.clip(np.searchsorted(zs, edge), 0, NZ - 1)
    r_edge = R[jedge, cols]
    R = np.where(inside, np.minimum(R, r_edge[None, :] - HEM_INSET), R)
    return R, inside.astype(np.float32)


# ---------------------------------------------------------------- 2. meshes

def mesh_from(name, V, F):
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(V))
    me.vertices.foreach_set("co", V.astype(np.float32).ravel())
    me.loops.add(F.size)
    me.loops.foreach_set("vertex_index", F.astype(np.int32).ravel())
    me.polygons.add(len(F))
    me.polygons.foreach_set("loop_start", np.arange(0, F.size, 3, dtype=np.int32))
    me.update(calc_edges=True)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def high_mesh(R, cx, cy, zs, interior):
    th = -math.pi + (np.arange(NT) + 0.5) / NT * 2 * math.pi
    X = cx[:, None] + R * np.cos(th)[None, :]
    Y = cy[:, None] + R * np.sin(th)[None, :]
    Z = np.repeat(zs[:, None], NT, axis=1)
    V = np.stack([X, Y, Z], -1).reshape(-1, 3)
    bottom, top = len(V), len(V) + 1
    V = np.vstack([V, [[cx[0], cy[0], 0.0], [cx[-1], cy[-1], zs[-1] + 0.004]]])
    jj, ii = np.meshgrid(np.arange(NZ - 1), np.arange(NT), indexing="ij")
    a = jj * NT + ii
    b = jj * NT + (ii + 1) % NT
    c = b + NT
    d = a + NT
    F = np.concatenate([np.stack([a, b, c], -1).reshape(-1, 3), np.stack([a, c, d], -1).reshape(-1, 3)])
    ring0 = np.arange(NT)
    ringN = (NZ - 1) * NT + np.arange(NT)
    cap0 = np.stack([np.full(NT, bottom), np.roll(ring0, -1), ring0], -1)
    capN = np.stack([ringN, np.roll(ringN, -1), np.full(NT, top)], -1)
    F = np.concatenate([F, cap0, capN])

    # Pivot: the axis of the lower body, on the ground.
    low = zs < 1.2
    piv = np.array([cx[low].mean(), cy[low].mean(), 0.0])
    V -= piv
    zscale = HEIGHT / V[:, 2].max()
    V[:, 2] *= zscale
    GRID.update(R=R, cx=cx, cy=cy, zs=zs, piv=piv, zscale=zscale)

    ob = mesh_from(NAME + "_high", V, F)
    inner = np.concatenate([interior.ravel(), [1.0, 0.0]]).astype(np.float32)
    attr = ob.data.attributes.new("interior", "FLOAT", "POINT")
    attr.data.foreach_set("value", inner)
    ob.data.shade_smooth()
    return ob


def decimate_to(ob, tris):
    md = ob.modifiers.new("dec", "DECIMATE")
    md.ratio = tris / triangles(ob)
    md.use_collapse_triangulate = True
    select_only(ob)
    bpy.ops.object.modifier_apply(modifier=md.name)


def lods(high):
    lod0 = high.copy()
    lod0.data = high.data.copy()
    bpy.context.scene.collection.objects.link(lod0)
    lod0.data.attributes.remove(lod0.data.attributes["interior"])
    decimate_to(lod0, LOD_TRIS[0] * 0.995)
    lod0.name = lod0.data.name = NAME + "_LOD0"
    out = [lod0]
    for k, t in enumerate(LOD_TRIS[1:], 1):
        lo = lod0.copy()
        lo.data = lod0.data.copy()
        bpy.context.scene.collection.objects.link(lo)
        decimate_to(lo, t * 0.995)
        lo.name = lo.data.name = f"{NAME}_LOD{k}"
        out.append(lo)
    layout = uv_layout()
    for o in out:
        o.data.shade_smooth()
        cylinder_uv(o, layout)
    return out


# ---------------------------------------------------------------- UVs

SEAM = math.pi / 2  # the back of the figure (+Y); the front faces -Y


def uv_layout():
    """One chart unrolled round the axis: u is the arc length along each horizontal slice,
    measured from the seam at the back and centred on the front; v is the mean arc length
    down the slices. Even texel density, no overlap, one seam. The floor gets a small
    island of its own in a corner (nobody sees it)."""
    R, cx, cy, zs = GRID["R"], GRID["cx"], GRID["cy"], GRID["zs"]
    # Arc lengths of a calmer surface: the big folds stay, the fine ripple (which would
    # stretch every slice and make neighbouring slices disagree) goes.
    R = gauss(gauss(R, 3.0, 1, True), 8.0, 0, False)
    k = np.arange(NT + 1)
    thk = SEAM + k * 2 * math.pi / NT
    ci = ((thk + math.pi) / (2 * math.pi) * NT - 0.5) % NT
    i0 = np.floor(ci).astype(int)
    f = ci - i0
    Rk = R[:, i0] * (1 - f) + R[:, (i0 + 1) % NT] * f
    X = cx[:, None] + Rk * np.cos(thk)[None, :]
    Y = cy[:, None] + Rk * np.sin(thk)[None, :]
    S = np.concatenate([np.zeros((NZ, 1)), np.cumsum(np.hypot(np.diff(X, axis=1), np.diff(Y, axis=1)), axis=1)], 1)
    C = S[:, -1]
    step = np.sqrt(np.diff(zs)[:, None] ** 2 + np.diff(X, axis=0) ** 2 + np.diff(Y, axis=0) ** 2).mean(1)
    Vrow = np.concatenate([[0.0], np.cumsum(step)])
    width, height = C.max() * 1.03, Vrow[-1]
    span = max(width, height)
    margin = 8 / TEX
    scale = (1 - 2 * margin) / span
    log(f"UV chart: widest slice {C.max():.2f} m (at {zs[C.argmax()]:.2f} m), slices at 0.05/0.5/1.3/2.0/2.4 m: "
        + "/".join(f"{np.interp(h, zs, C):.2f}" for h in (0.05, 0.5, 1.3, 2.0, 2.4))
        + f", height {height:.2f} m, {scale * TEX:.0f} px/m")
    return dict(S=S, C=C, V=Vrow, scale=scale, margin=margin, u0=0.5, v0=margin + (1 - 2 * margin - height * scale) / 2)


def cylinder_uv(ob, L):
    cx, cy, zs = GRID["cx"], GRID["cy"], GRID["zs"]
    piv, zscale = GRID["piv"], GRID["zscale"]
    me = ob.data
    co = np.empty(len(me.vertices) * 3, np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    x, y, z = co[:, 0] + piv[0], co[:, 1] + piv[1], co[:, 2] / zscale
    jf = np.clip(z / zs[-1] * (NZ - 1), 0, NZ - 1.0001)
    j0 = np.floor(jf).astype(int)
    fj = jf - j0
    ax = np.interp(jf, np.arange(NZ), cx)
    ay = np.interp(jf, np.arange(NZ), cy)
    th = np.arctan2(y - ay, x - ax)
    r = np.hypot(x - ax, y - ay)
    kf = np.clip(((th - SEAM) % (2 * math.pi)) / (2 * math.pi) * NT, 0, NT - 1e-4)
    k0 = np.floor(kf).astype(int)
    fk = kf - k0
    S = L["S"]
    s = (S[j0, k0] * (1 - fk) + S[j0, k0 + 1] * fk) * (1 - fj) + (S[j0 + 1, k0] * (1 - fk) + S[j0 + 1, k0 + 1] * fk) * fj
    C = np.interp(jf, np.arange(NZ), L["C"])
    u = s - C / 2
    v = np.interp(jf, np.arange(NZ), L["V"])

    nl = len(me.loops)
    lv = np.empty(nl, np.int32)
    me.loops.foreach_get("vertex_index", lv)
    starts = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_start", starts)
    assert np.all(np.diff(starts) == 3), "triangles expected"
    tri = lv.reshape(-1, 3)
    cross = (u[tri].max(1) - u[tri].min(1)) > C[tri].mean(1) / 2
    floor = (z[tri] < 0.002).all(1)
    u, v = untangle(me, tri, u, v, cross, floor, r < 0.002, ob.name)
    U, Vv, Cf = u[tri], v[tri], C[tri]
    # Faces across the seam: move the loops on the near side of it round by one slice length.
    U = np.where(cross[:, None] & (U < 0), U + Cf, U)
    # The apex of the hood: no direction of its own, take the face's others.
    apex = r[tri] < 0.002
    if apex.any():
        rows = apex.any(1) & ~apex.all(1)
        mean = (U * ~apex).sum(1) / np.maximum(1, (~apex).sum(1))
        U = np.where(apex & rows[:, None], mean[:, None], U)
    uu = L["u0"] + U * L["scale"]
    vv = L["v0"] + Vv * L["scale"]
    # The floor: its own little island in the lower left corner.
    m = L["margin"]
    uu = np.where(floor[:, None], m + (0.5 - x[tri] + piv[0]) * 0.03, uu)  # seen from below
    vv = np.where(floor[:, None], m + (0.5 + y[tri] - piv[1]) * 0.03, vv)
    uv = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap")
    uv.data.foreach_set("uv", np.stack([uu, vv], -1).astype(np.float32).ravel())
    me.update()


def untangle(me, tri, u, v, frozen_faces, floor, apex, name, rounds=60):
    """The chart maps the surface by direction round the axis, so on fold walls that face
    sideways, decimated triangles can land folded over. Relax the UVs of the vertices of
    folded triangles (and, if needed, their neighbours) towards the mean of their
    neighbours until nothing is folded. Seam, floor and apex vertices stay put."""
    ev = np.empty(len(me.edges) * 2, np.int32)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape(-1, 2)
    e0 = np.concatenate([ev[:, 0], ev[:, 1]])
    e1 = np.concatenate([ev[:, 1], ev[:, 0]])
    nv = len(u)
    fixed = np.zeros(nv, bool)
    fixed[tri[frozen_faces].ravel()] = True
    fixed |= apex
    cnt = np.maximum(np.bincount(e0, minlength=nv), 1)
    live = ~frozen_faces & ~floor

    def folded():
        a = (u[tri[:, 1]] - u[tri[:, 0]]) * (v[tri[:, 2]] - v[tri[:, 0]]) -             (v[tri[:, 1]] - v[tri[:, 0]]) * (u[tri[:, 2]] - u[tri[:, 0]])
        return (a <= 0) & live
    u, v = u.copy(), v.copy()
    first = folded().sum()
    for k in range(rounds):
        bad = folded()
        if not bad.any():
            break
        mov = np.zeros(nv, bool)
        mov[tri[bad].ravel()] = True
        for _ in range(1 + k // 6):
            mov[e1[mov[e0]]] = True
        mov &= ~fixed
        for _ in range(8):
            su = np.bincount(e0, u[e1], nv) / cnt
            sv = np.bincount(e0, v[e1], nv) / cnt
            u = np.where(mov, su, u)
            v = np.where(mov, sv, v)
    log(f"{name}: folded UV triangles {first} -> {folded().sum()}")
    return u, v


def uv_report(ob):
    me = ob.data
    me.calc_loop_triangles()
    n = len(me.loop_triangles)
    loops = np.empty(n * 3, np.int32)
    me.loop_triangles.foreach_get("loops", loops)
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)[loops].reshape(n, 3, 2)
    vi = np.empty(n * 3, np.int32)
    me.loop_triangles.foreach_get("vertices", vi)
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    p = co.reshape(-1, 3)[vi].reshape(n, 3, 3)
    area3 = 0.5 * np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1).sum()
    e1, e2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    sa = 0.5 * (e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0])
    # Overlap: rasterise every UV triangle at 512 and count pixels covered twice.
    G = TEX
    cover = np.zeros((G, G), np.int16)
    for t in uv * G:
        x0, y0 = np.floor(t.min(0)).astype(int)
        x1, y1 = np.ceil(t.max(0)).astype(int)
        xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1, G)) + 0.5, np.arange(max(y0, 0), min(y1, G)) + 0.5)
        if xs.size == 0:
            continue
        (ax, ay), (bx, by), (cx_, cy_) = t
        d = (by - cy_) * (ax - cx_) + (cx_ - bx) * (ay - cy_)
        if abs(d) < 1e-12:
            continue
        l1 = ((by - cy_) * (xs - cx_) + (cx_ - bx) * (ys - cy_)) / d
        l2 = ((cy_ - ay) * (xs - cx_) + (ax - cx_) * (ys - cy_)) / d
        inside = (l1 >= 0) & (l2 >= 0) & (l1 + l2 <= 1)
        cover[ys[inside].astype(int), xs[inside].astype(int)] += 1
    used = (cover > 0).mean()
    over = (cover > 1).sum() / max(1, (cover > 0).sum())
    density = TEX * math.sqrt(abs(sa).sum() / area3)
    fz = p[sa < 0, :, 2].mean(1)
    hist = np.histogram(fz, bins=[0, 0.01, 0.3, 1.0, 2.0, 2.4, 2.7])[0]
    log(f"{ob.name}: flipped by height 0-1cm/-30cm/-1m/-2m/-2.4m/top: {'/'.join(map(str, hist))}")
    log(f"{ob.name}: {n} tris, UV fill {used * 100:.0f}%, overlapping pixels {over * 100:.2f}%, "
        f"flipped tris {(sa < 0).sum()} of {n}, texel density {density:.0f} px/m")
    return cover > 0


# ---------------------------------------------------------------- 3. material and bakes

class Nodes:
    """Small helper for building shader node trees in code."""

    def __init__(self, mat):
        self.nt = mat.node_tree
        self.nt.nodes.clear()

    def new(self, kind, **props):
        n = self.nt.nodes.new(kind)
        for k, v in props.items():
            setattr(n, k, v)
        return n

    def feed(self, sock, x):
        if hasattr(x, "is_output") or hasattr(x, "links"):
            self.nt.links.new(x, sock)
        elif isinstance(x, (tuple, list)):
            sock.default_value = tuple(x) if len(sock.default_value) == len(x) else tuple(x) + (1.0,)
        else:
            sock.default_value = x

    def math(self, op, a, b=0.0, clamp=False):
        n = self.new("ShaderNodeMath", operation=op, use_clamp=clamp)
        self.feed(n.inputs[0], a)
        self.feed(n.inputs[1], b)
        return n.outputs[0]

    def mix(self, a, b, t):
        n = self.new("ShaderNodeMix", data_type="FLOAT", clamp_factor=True)
        self.feed(n.inputs[0], t)
        self.feed(n.inputs[2], a)
        self.feed(n.inputs[3], b)
        return n.outputs[0]

    def mixc(self, a, b, t):
        n = self.new("ShaderNodeMix", data_type="RGBA", blend_type="MIX", clamp_factor=True)
        self.feed(n.inputs[0], t)
        self.feed(n.inputs[6], a)
        self.feed(n.inputs[7], b)
        return n.outputs[2]

    def ramp(self, x, lo, hi):
        n = self.new("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP", clamp=True)
        self.feed(n.inputs["Value"], x)
        n.inputs["From Min"].default_value = lo
        n.inputs["From Max"].default_value = hi
        return n.outputs["Result"]

    def noise(self, vec, scale, detail=2.0, rough=0.5, distortion=0.0):
        m = self.new("ShaderNodeMapping")
        self.feed(m.inputs["Vector"], vec)
        m.inputs["Scale"].default_value = scale
        n = self.new("ShaderNodeTexNoise", noise_dimensions="3D")
        self.feed(n.inputs["Vector"], m.outputs[0])
        n.inputs["Scale"].default_value = 1.0
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        n.inputs["Distortion"].default_value = distortion
        return n.outputs["Fac"]

    def ridge(self, x):
        """1 where the noise crosses its middle, falling off either side."""
        return self.math("SUBTRACT", 1.0, self.math("ABSOLUTE", self.math("SUBTRACT", self.math("MULTIPLY", x, 2.0), 1.0)))

    def rgb(self, lum, tint):
        n = self.new("ShaderNodeCombineColor")
        for k in range(3):
            self.feed(n.inputs[k], self.math("MULTIPLY", lum, tint[k]))
        return n.outputs[0]


def source_material():
    """Procedural wet wool on the high mesh. Returns the material and its four outputs."""
    mat = bpy.data.materials.new("ono_source")
    mat.use_nodes = True
    N = Nodes(mat)
    tc = N.new("ShaderNodeTexCoord")
    pos = tc.outputs["Object"]
    sep = N.new("ShaderNodeSeparateXYZ")
    N.feed(sep.inputs[0], pos)
    z = sep.outputs["Z"]
    geo = N.new("ShaderNodeNewGeometry")
    nz = N.new("ShaderNodeSeparateXYZ")
    N.feed(nz.inputs[0], geo.outputs["Normal"])
    up = N.ramp(nz.outputs["Z"], 0.15, 0.75)                 # faces that look up (shoulders, hood)
    inner = N.new("ShaderNodeAttribute", attribute_type="GEOMETRY", attribute_name="interior").outputs["Fac"]
    inner = N.ramp(inner, 0.2, 0.8)

    # Cloth grain: warp threads as fine vertical striations, slubs, felted fuzz.
    warp = N.noise(pos, (140.0, 140.0, 9.0), detail=3, rough=0.55)
    slub = N.noise(pos, (30.0, 30.0, 4.0), detail=2)
    fuzz = N.noise(pos, (70.0, 70.0, 70.0), detail=4, rough=0.6)
    grain = N.math("ADD", N.math("MULTIPLY", warp, 0.55), N.math("ADD", N.math("MULTIPLY", slub, 0.3),
                                                                     N.math("MULTIPLY", fuzz, 0.15)))
    crest = N.ramp(N.new("ShaderNodeNewGeometry").outputs["Pointiness"], 0.5, 0.58)  # fold ridges

    # Water: broad streaks and thin drips, from the head and shoulders down.
    from_top = N.ramp(z, 0.7, 2.3)
    # Runs of water are the ridges of stretched noise: long, narrow, wandering a little.
    streak = N.ramp(N.ridge(N.noise(pos, (16.0, 16.0, 0.45), detail=2, distortion=0.12)), 0.8, 0.94)
    drips = N.ramp(N.ridge(N.noise(pos, (42.0, 42.0, 0.9), detail=1)), 0.9, 0.975)
    wet_amount = N.math("ADD", N.math("MULTIPLY", from_top, 0.75), 0.25)
    wet = N.math("MAXIMUM", N.math("MULTIPLY", streak, wet_amount), N.math("MULTIPLY", drips, from_top))
    wet = N.math("MAXIMUM", wet, N.math("MULTIPLY", up, N.math("MULTIPLY", from_top, 0.8)))
    wet = N.math("MULTIPLY", wet, N.ramp(z, 0.25, 0.6), clamp=True)

    # Hem: dark wet mud along the ground, paler dried dirt above it, both with ragged edges.
    edge_n = N.noise(pos, (6.0, 6.0, 0.0), detail=3)
    mud_line = N.math("ADD", N.math("MULTIPLY", edge_n, 0.16), 0.04)
    mud = N.ramp(N.math("SUBTRACT", mud_line, z), -0.02, 0.03)
    dirt_line = N.math("ADD", N.math("MULTIPLY", N.noise(pos, (3.0, 3.0, 0.0), detail=2), 0.35), 0.18)
    dirt = N.ramp(N.math("SUBTRACT", dirt_line, z), -0.05, 0.12)
    splash = N.ramp(N.noise(pos, (24.0, 24.0, 6.0), detail=3), 0.45, 0.6)
    dirt = N.math("MULTIPLY", dirt, N.math("ADD", N.math("MULTIPLY", splash, 0.6), 0.4))

    # Albedo (linear): near-black wool, ridges a touch faded, wet darker, dirt paler, mud brown-black.
    lum = N.math("MULTIPLY", N.math("ADD", N.math("MULTIPLY", grain, 0.7), 0.65), 0.032)
    lum = N.math("ADD", lum, N.math("MULTIPLY", crest, 0.004))
    lum = N.math("MULTIPLY", lum, N.mix(1.0, 0.62, wet))
    col = N.rgb(lum, (1.0, 0.985, 0.95))
    col = N.mixc(col, N.rgb(N.math("ADD", N.math("MULTIPLY", splash, 0.03), 0.075), (1.0, 0.93, 0.8)), dirt)
    col = N.mixc(col, (0.034, 0.027, 0.02), mud)
    col = N.mixc(col, (0.006, 0.006, 0.006), inner)

    rough = N.math("ADD", N.math("MULTIPLY", grain, 0.12), 0.8)
    rough = N.mix(rough, 0.3, wet)
    rough = N.mix(rough, 0.95, N.math("MULTIPLY", dirt, N.math("SUBTRACT", 1.0, mud)))
    rough = N.mix(rough, 0.5, mud)
    rough = N.mix(rough, 0.95, inner)

    # Bump: grain, plus the raised lips of drips and streaks.
    height = N.math("ADD", grain, N.math("MULTIPLY", N.math("ADD", drips, N.math("MULTIPLY", streak, 0.4)), 0.35))
    bump = N.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.45
    bump.inputs["Distance"].default_value = 0.0015
    N.feed(bump.inputs["Height"], height)

    bsdf = N.new("ShaderNodeBsdfPrincipled")
    N.feed(bsdf.inputs["Base Color"], col)
    N.feed(bsdf.inputs["Roughness"], rough)
    N.feed(bsdf.inputs["Normal"], bump.outputs["Normal"])
    out = N.new("ShaderNodeOutputMaterial")
    emit = N.new("ShaderNodeEmission")
    return mat, N, {"bsdf": bsdf, "out": out, "emit": emit, "color": col, "rough": rough, "inner": inner}


def new_image(name, data):
    img = bpy.data.images.new(name, TEX, TEX, alpha=False, is_data=data)
    img.colorspace_settings.name = "Non-Color" if data else "sRGB"
    return img


def bake(high, lod0, kind, image, samples):
    mat = lod0.data.materials[0]
    node = mat.node_tree.nodes.get("bake_target")
    node.image = image
    mat.node_tree.nodes.active = node
    sc = bpy.context.scene
    sc.cycles.samples = samples
    high.select_set(True)
    lod0.select_set(True)
    bpy.context.view_layer.objects.active = lod0
    t = time.time()
    bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=0.035, max_ray_distance=0.09,
                        margin=12, margin_type="EXTEND", use_clear=True, normal_space="TANGENT")
    log(f"bake {kind} -> {image.name} in {time.time() - t:.0f}s")
    return np.array(image.pixels[:], np.float32).reshape(TEX, TEX, 4)


def textures(high, lod0):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.use_denoising = False
    world = bpy.data.worlds.new("bake_world")
    sc.world = world
    world.light_settings.distance = 0.3

    mat, N, o = source_material()
    high.data.materials.clear()
    high.data.materials.append(mat)
    nt = N.nt

    target = bpy.data.materials.new(NAME)
    target.use_nodes = True
    tn = target.node_tree.nodes.new("ShaderNodeTexImage")
    tn.name = "bake_target"
    for ob in (lod0,):
        ob.data.materials.clear()
        ob.data.materials.append(target)

    def show(sock):
        for l in list(o["out"].inputs["Surface"].links):
            nt.links.remove(l)
        if sock is None:
            nt.links.new(o["bsdf"].outputs[0], o["out"].inputs["Surface"])
        else:
            nt.links.new(sock, o["emit"].inputs["Color"])
            nt.links.new(o["emit"].outputs[0], o["out"].inputs["Surface"])

    select_only(lod0)
    show(None)
    nor = bake(high, lod0, "NORMAL", new_image("nor", True), 4)
    show(o["color"])
    diff = bake(high, lod0, "EMIT", new_image("diff", False), 4)
    show(o["rough"])
    rough = bake(high, lod0, "EMIT", new_image("rough", True), 4)
    show(o["inner"])
    inner = bake(high, lod0, "EMIT", new_image("inner", True), 2)
    show(None)
    # AO rays must see only the high mesh: the game meshes sit inside it and would shade it.
    others = [o for o in bpy.context.scene.objects if o not in (high, lod0)]
    for o in others:
        o.hide_render = True
    for attr in ("visible_diffuse", "visible_glossy", "visible_transmission", "visible_volume_scatter", "visible_shadow"):
        setattr(lod0, attr, False)
    ao = bake(high, lod0, "AO", new_image("ao", True), 48)
    for attr in ("visible_diffuse", "visible_glossy", "visible_transmission", "visible_volume_scatter", "visible_shadow"):
        setattr(lod0, attr, True)
    for o in others:
        o.hide_render = False

    os.makedirs(os.path.join(OUT, "textures"), exist_ok=True)

    def save(name, px, data):
        img = new_image(name, data)
        img.pixels.foreach_set(px.astype(np.float32).ravel())
        img.filepath_raw = os.path.join(OUT, "textures", f"{NAME}_{name}_1k.png")
        img.file_format = "PNG"
        img.save()
        return img.filepath_raw

    a = ao[..., 0] * (1.0 - 0.85 * inner[..., 0])
    arm = np.stack([a, rough[..., 0], np.zeros_like(a), np.ones_like(a)], -1)
    # Texels the bake never reached (outside the chart and its margin) take the figure's
    # mean, so the map's average is the cloth's: Unity grades the albedo by that average.
    empty = diff[..., :3].max(-1) <= 0.0
    used = GRID["cover"]
    for px in (diff, arm):
        px[empty] = px[used].mean(0)
    nor[empty] = (0.5, 0.5, 1.0, 1.0)
    log(f"filled {empty.mean() * 100:.0f}% unused texels")
    paths = [save("diff", diff, False), save("nor_gl", nor, True), save("arm", arm, True)]
    # Stats for the report (diff pixels are sRGB-encoded; convert for the linear mean).
    lin = np.where(diff[..., :3] <= 0.04045, diff[..., :3] / 12.92, ((diff[..., :3] + 0.055) / 1.055) ** 2.4)
    used = GRID["cover"]
    lumi = (lin @ np.array([0.2126, 0.7152, 0.0722]))[used]
    rg, ag = rough[..., 0][used], a[used]
    log(f"on the figure: albedo linear luminance mean {lumi.mean():.4f}, p5 {np.percentile(lumi, 5):.4f}, "
        f"p95 {np.percentile(lumi, 95):.4f}; roughness p5 {np.percentile(rg, 5):.2f}, mean {rg.mean():.2f}; "
        f"AO mean {ag.mean():.2f}, p5 {np.percentile(ag, 5):.2f}")
    for p in paths:
        log("wrote", p)
    return paths


# ---------------------------------------------------------------- 4. export and control renders

def game_material(objs):
    mat = bpy.data.materials.get(NAME)
    nt = mat.node_tree
    nt.nodes.clear()
    tex = os.path.join(OUT, "textures")

    def img(kind, data):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(os.path.join(tex, f"{NAME}_{kind}_1k.png"), check_existing=False)
        if data:
            n.image.colorspace_settings.name = "Non-Color"
        return n
    d, a, nm = img("diff", False), img("arm", True), img("nor_gl", True)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(a.outputs["Color"], sep.inputs["Color"])
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = "RGBA"
    mul.blend_type = "MULTIPLY"
    mul.inputs[0].default_value = 1.0
    nt.links.new(d.outputs["Color"], mul.inputs[6])
    nt.links.new(sep.outputs[0], mul.inputs[7])
    nt.links.new(mul.outputs[2], bsdf.inputs["Base Color"])
    nt.links.new(sep.outputs[1], bsdf.inputs["Roughness"])
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(mat)


def export(objs):
    path = os.path.join(OUT, NAME + ".fbx")
    os.makedirs(OUT, exist_ok=True)
    select_only(objs)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", use_mesh_modifiers=True, use_tspace=False,
                             path_mode="STRIP", add_leaf_bones=False, bake_anim=False)
    for o in objs:
        co = np.empty(len(o.data.vertices) * 3, np.float32)
        o.data.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3)
        log(f"EXPORT {o.name}: {triangles(o)} tris, x {co[:, 0].min():.3f}..{co[:, 0].max():.3f}, "
            f"y {co[:, 1].min():.3f}..{co[:, 1].max():.3f}, z {co[:, 2].min():.3f}..{co[:, 2].max():.3f}")
    log("EXPORT", path)


def control_renders(lod0):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 48
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 540, 960
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.exposure = 0.0
    world = bpy.data.worlds.new("dark")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.004, 0.0045, 0.005, 1)
    sc.world = world
    for o in sc.objects:
        o.hide_render = o is not lod0
    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, -0.002))
    gm = bpy.data.materials.new("ground")
    gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.012, 0.012, 0.011, 1)
    gm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.85
    bpy.context.active_object.data.materials.append(gm)
    key = bpy.data.lights.new("key", "SPOT")
    key.energy = 2600
    key.spot_size = math.radians(55)
    key.shadow_soft_size = 0.25
    k = bpy.data.objects.new("key", key)
    sc.collection.objects.link(k)
    kp = Vector((2.2, -2.4, 4.6))
    k.location = kp
    k.rotation_euler = (Vector((0, 0, 1.4)) - kp).to_track_quat("-Z", "Y").to_euler()
    cam_d = bpy.data.cameras.new("cam")
    cam_d.lens = 50
    cam = bpy.data.objects.new("cam", cam_d)
    sc.collection.objects.link(cam)
    sc.camera = cam
    target = Vector((0, 0, 1.3))
    os.makedirs(SCRATCH, exist_ok=True)
    for name, d in (("front", Vector((0, -1, 0.02))), ("three_quarter", Vector((-0.75, -0.66, 0.06)))):
        cam.location = target + d.normalized() * 5.2
        cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(SCRATCH, f"ono_figure_{name}.png")
        bpy.ops.render.render(write_still=True)
        log("RENDER", sc.render.filepath)


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    pts = raw_points()
    log(f"sampled {len(pts)} points; raw dims {np.ptp(pts, 0).round(3)} m")
    pts = tilt_head(pts)
    R, cx, cy, zs, hem = range_map(pts)
    R, interior = ragged_hem(R, zs, hem)
    del pts
    high = high_mesh(R, cx, cy, zs, interior)
    log(f"high mesh: {triangles(high)} tris")
    objs = lods(high)
    GRID["cover"] = uv_report(objs[0])
    for o in objs[1:]:
        uv_report(o)
    textures(high, objs[0])
    game_material(objs)
    export(objs)
    if "preview" in args():
        bpy.data.objects.remove(high)
        control_renders(objs[0])


if __name__ == "__main__":
    build()
