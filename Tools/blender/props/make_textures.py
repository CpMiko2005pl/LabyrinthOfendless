"""Bake the four 1024x1024 texture sets shared by the scripted props.

Each set is a procedural Blender material laid out in UV space (0..1) and baked
with Cycles on the CPU onto a flat plane: base colour (sRGB), tangent-space
normal (OpenGL, Y+) and a packed arm map (R ambient occlusion, G roughness,
B metallic), named like the Poly Haven props: <set>_diff_1k.png,
<set>_nor_gl_1k.png, <set>_arm_1k.png.

Run:  blender -b -P make_textures.py -- <project root> [set ...]
Sets: rusty_iron, bone, wet_wood, dirty_cloth.

Region layout that the prop scripts rely on:
  wet_wood     u < 0.5 wood grain running along V; u >= 0.5 pitch-soaked rag wrap
  dirty_cloth  u < 0.85 undyed wool blanket; u >= 0.85 old leather (straps)
"""
import bpy
import numpy as np
import os
import sys

RES = 1024
PROPS = "Assets/_Project/Models/Props"
TARGET = {
    "rusty_iron": "iron_gibbet_cage",
    "bone": "bones",
    "wet_wood": "wall_torch",
    "dirty_cloth": "bedroll",
}


def lin(c):
    """sRGB 0..255 triple -> linear RGBA."""
    def f(v):
        v /= 255.0
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return (f(c[0]), f(c[1]), f(c[2]), 1.0)


class G:
    """Tiny node-graph helper."""

    def __init__(self, mat):
        mat.use_nodes = True
        self.nt = mat.node_tree
        self.nt.nodes.clear()
        self.uv = self.n("ShaderNodeTexCoord").outputs["UV"]

    def n(self, kind, **props):
        node = self.nt.nodes.new(kind)
        for k, v in props.items():
            setattr(node, k, v)
        return node

    def link(self, a, b):
        self.nt.links.new(a, b)

    def inp(self, node, name, v):
        """Set or link an input."""
        if hasattr(v, "is_output") or hasattr(v, "links"):
            self.link(v, node.inputs[name])
        else:
            node.inputs[name].default_value = v

    def vec(self, sx, sy, ox=0.0, oy=0.0):
        m = self.n("ShaderNodeMapping")
        self.link(self.uv, m.inputs["Vector"])
        m.inputs["Scale"].default_value = (sx, sy, 1.0)
        m.inputs["Location"].default_value = (ox, oy, 0.0)
        return m.outputs["Vector"]

    def noise(self, vec, scale, detail=4.0, rough=0.5, dist=0.0, out="Fac"):
        t = self.n("ShaderNodeTexNoise")
        self.link(vec, t.inputs["Vector"])
        t.inputs["Scale"].default_value = scale
        t.inputs["Detail"].default_value = detail
        t.inputs["Roughness"].default_value = rough
        t.inputs["Distortion"].default_value = dist
        return t.outputs[out]

    def voronoi(self, vec, scale, feature="F1", out="Distance", rand=1.0):
        t = self.n("ShaderNodeTexVoronoi", feature=feature)
        self.link(vec, t.inputs["Vector"])
        t.inputs["Scale"].default_value = scale
        t.inputs["Randomness"].default_value = rand
        return t.outputs[out]

    def wave(self, vec, scale, axis="X", dist=0.0, detail=2.0, profile="SIN"):
        t = self.n("ShaderNodeTexWave", wave_type="BANDS", bands_direction=axis, wave_profile=profile)
        self.link(vec, t.inputs["Vector"])
        t.inputs["Scale"].default_value = scale
        t.inputs["Distortion"].default_value = dist
        t.inputs["Detail"].default_value = detail
        return t.outputs["Fac"]

    def ramp(self, fac, stops, colour=False):
        r = self.n("ShaderNodeValToRGB")
        self.link(fac, r.inputs["Fac"])
        els = r.color_ramp.elements
        while len(els) > 1:
            els.remove(els[-1])
        for i, (p, c) in enumerate(stops):
            e = els[0] if i == 0 else els.new(p)
            e.position = p
            e.color = c if colour else (c, c, c, 1.0)
        return r.outputs["Color"]

    def math(self, op, a, b=0.0, clamp=False):
        m = self.n("ShaderNodeMath", operation=op, use_clamp=clamp)
        if isinstance(a, (int, float)):
            m.inputs[0].default_value = a
        else:
            self.link(a, m.inputs[0])
        if isinstance(b, (int, float)):
            m.inputs[1].default_value = b
        else:
            self.link(b, m.inputs[1])
        return m.outputs[0]

    def mixc(self, fac, a, b):
        m = self.n("ShaderNodeMix", data_type="RGBA", blend_type="MIX")
        for idx, v in ((0, fac), (6, a), (7, b)):
            if isinstance(v, (int, float)) or isinstance(v, tuple):
                m.inputs[idx].default_value = v
            else:
                self.link(v, m.inputs[idx])
        return m.outputs[2]

    def mixf(self, fac, a, b):
        m = self.n("ShaderNodeMix", data_type="FLOAT", blend_type="MIX")
        for idx, v in ((0, fac), (2, a), (3, b)):
            if isinstance(v, (int, float)):
                m.inputs[idx].default_value = v
            else:
                self.link(v, m.inputs[idx])
        return m.outputs[0]

    def finish(self, colour, height, rough, metal, ao, slope):
        """Build the three outputs; returns dict of output sockets to switch between."""
        comb = self.n("ShaderNodeCombineColor")
        for i, v in enumerate((ao, rough, metal)):
            if isinstance(v, (int, float)):
                comb.inputs[i].default_value = v
            else:
                self.link(v, comb.inputs[i])
        # The normal map is derived from a baked height field (see height_to_normal),
        # which gives steadier strength than baking a Bump node.
        self.slope = slope
        bsdf = self.n("ShaderNodeEmission")
        self.link(height, bsdf.inputs["Color"])
        e_col = self.n("ShaderNodeEmission")
        self.link(colour, e_col.inputs["Color"])
        e_arm = self.n("ShaderNodeEmission")
        self.link(comb.outputs[0], e_arm.inputs["Color"])
        out = self.n("ShaderNodeOutputMaterial")
        return {"diff": e_col.outputs[0], "arm": e_arm.outputs[0], "nor": bsdf.outputs[0], "out": out}


def build_rusty_iron(g):
    big = g.noise(g.vec(1, 1), 5.0, 6.0, 0.6, 0.4)
    mid = g.noise(g.vec(1, 1, 3.1, 7.7), 22.0, 6.0, 0.65)
    rust_mask = g.ramp(g.math("ADD", g.math("MULTIPLY", big, 0.75), g.math("MULTIPLY", mid, 0.35)),
                       [(0.5, 0.0), (0.62, 1.0)])
    soot = g.ramp(g.noise(g.vec(1, 1, 11.0, 2.0), 9.0, 5.0, 0.6), [(0.55, 0.0), (0.7, 1.0)])
    pits = g.voronoi(g.vec(1, 1), 140.0)
    pits = g.ramp(pits, [(0.0, 0.0), (0.18, 1.0)])           # 0 in the pit centre
    grain = g.noise(g.vec(1, 1), 260.0, 2.0, 0.5)
    flake = g.noise(g.vec(1, 1, 5.0, 5.0), 60.0, 8.0, 0.7)
    iron_c = g.mixc(g.noise(g.vec(1, 1, 9, 9), 40.0, 3.0), lin((40, 39, 38)), lin((58, 54, 50)))
    rust_c = g.mixc(g.noise(g.vec(1, 1, 2, 4), 30.0, 6.0, 0.6), lin((60, 39, 27)), lin((90, 53, 32)))
    rust_c = g.mixc(g.ramp(flake, [(0.45, 0.0), (0.7, 1.0)]), rust_c, lin((48, 32, 23)))
    col = g.mixc(rust_mask, iron_c, rust_c)
    col = g.mixc(g.math("MULTIPLY", soot, 0.8), col, lin((20, 18, 17)))
    col = g.mixc(g.math("SUBTRACT", 1.0, pits, clamp=True), col, lin((45, 27, 18)))
    height = g.math("ADD", g.math("MULTIPLY", rust_mask, 0.35),
                    g.math("ADD", g.math("MULTIPLY", flake, g.math("MULTIPLY", rust_mask, 0.6)),
                           g.math("ADD", g.math("MULTIPLY", pits, 0.25), g.math("MULTIPLY", grain, 0.08))))
    rough = g.mixf(rust_mask, 0.5, 0.9)
    rough = g.math("ADD", rough, g.math("MULTIPLY", g.math("SUBTRACT", grain, 0.5), 0.12))
    metal = g.mixf(rust_mask, 0.75, 0.05)
    metal = g.mixf(soot, metal, 0.2)
    ao = g.math("ADD", 0.72, g.math("MULTIPLY", pits, 0.28))
    return g.finish(col, height, rough, metal, ao, 0.28)


def build_bone(g):
    v = g.vec(1, 1)
    blot = g.noise(v, 6.0, 6.0, 0.62, 0.3)
    stain = g.ramp(g.noise(g.vec(1, 1, 4, 4), 4.0, 8.0, 0.65, 0.5), [(0.42, 0.0), (0.62, 1.0)])
    dirt = g.ramp(g.noise(g.vec(1, 1, 7, 1), 14.0, 8.0, 0.7), [(0.55, 0.0), (0.72, 1.0)])
    pores = g.noise(v, 300.0, 3.0, 0.6)
    fibre = g.noise(g.vec(3, 30), 30.0, 5.0, 0.55)              # fibres running along V
    cracks = g.voronoi(g.vec(1, 1, 3, 3), 18.0, "DISTANCE_TO_EDGE")
    cracks = g.ramp(cracks, [(0.0, 0.0), (0.012, 1.0)])
    base = g.mixc(blot, lin((124, 115, 92)), lin((94, 86, 68)))
    base = g.mixc(g.math("MULTIPLY", fibre, 0.35), base, lin((138, 126, 98)))
    col = g.mixc(g.math("MULTIPLY", stain, 0.8), base, lin((92, 74, 48)))
    col = g.mixc(g.math("MULTIPLY", dirt, 0.75), col, lin((58, 50, 40)))
    col = g.mixc(g.math("MULTIPLY", g.math("SUBTRACT", 1.0, cracks, clamp=True), 0.3), col, lin((70, 60, 45)))
    height = g.math("ADD", g.math("MULTIPLY", pores, 0.25),
                    g.math("ADD", g.math("MULTIPLY", fibre, 0.35), g.math("MULTIPLY", cracks, 0.12)))
    rough = g.math("ADD", g.mixf(dirt, 0.62, 0.85), g.math("MULTIPLY", g.math("SUBTRACT", pores, 0.5), 0.15))
    ao = g.math("ADD", 0.7, g.math("MULTIPLY", cracks, 0.3))
    ao = g.math("SUBTRACT", ao, g.math("MULTIPLY", dirt, 0.12))
    return g.finish(col, height, rough, 0.0, ao, 0.18)


def build_wet_wood(g):
    right = g.math("GREATER_THAN", g.sep_u(), 0.5)
    # wood: grain along V
    vg = g.vec(1, 1)
    streak = g.noise(g.vec(60, 2.5), 1.0, 8.0, 0.65, 0.6)
    rings = g.wave(g.vec(1, 0.05), 55.0, "X", 6.0, 3.0)
    knots = g.ramp(g.voronoi(g.vec(4, 1.2, 1, 1), 3.0), [(0.0, 1.0), (0.06, 0.0)])
    wood = g.mixc(streak, lin((34, 25, 18)), lin((60, 43, 30)))
    wood = g.mixc(g.math("MULTIPLY", rings, 0.45), wood, lin((34, 25, 19)))
    wood = g.mixc(knots, wood, lin((26, 19, 14)))
    wet = g.ramp(g.noise(vg, 7.0, 5.0, 0.6), [(0.45, 0.0), (0.65, 1.0)])
    wood = g.mixc(g.math("MULTIPLY", wet, 0.5), wood, lin((30, 23, 18)))
    wh = g.math("ADD", g.math("MULTIPLY", streak, 0.5), g.math("MULTIPLY", rings, 0.35))
    wh = g.math("SUBTRACT", wh, g.math("MULTIPLY", knots, 0.3))
    wrough = g.mixf(wet, 0.62, 0.38)
    # wrap: rag strips wound round, soaked in pitch and charred
    weave = g.math("MULTIPLY", g.wave(g.vec(1, 1), 180.0, "X"), g.wave(g.vec(1, 1), 180.0, "Y"))
    strips = g.wave(g.vec(1, 1, 0.0, 0.0), 22.0, "Y", 3.0, 2.0)
    char = g.ramp(g.noise(g.vec(1, 1, 2, 9), 9.0, 7.0, 0.65), [(0.32, 0.0), (0.5, 1.0)])
    cloth = g.mixc(g.noise(g.vec(1, 1), 40.0, 4.0), lin((48, 41, 33)), lin((68, 58, 45)))
    wrap = g.mixc(char, cloth, lin((24, 21, 18)))
    wrap = g.mixc(g.math("MULTIPLY", g.ramp(g.noise(g.vec(1, 1, 3, 3), 25.0, 6.0), [(0.55, 0.0), (0.7, 1.0)]), 0.9),
                  wrap, lin((12, 11, 10)))
    rh = g.math("ADD", g.math("MULTIPLY", strips, 0.6), g.math("MULTIPLY", weave, 0.2))
    rrough = g.mixf(char, 0.85, 0.7)
    col = g.mixc(right, wood, wrap)
    height = g.mixf(right, wh, rh)
    rough = g.mixf(right, wrough, rrough)
    ao = g.mixf(right, g.math("ADD", 0.8, g.math("MULTIPLY", wh, 0.2)), g.math("ADD", 0.55, g.math("MULTIPLY", strips, 0.45)))
    return g.finish(col, height, rough, 0.0, ao, 0.25)


def build_dirty_cloth(g):
    right = g.math("GREATER_THAN", g.sep_u(), 0.85)
    weave = g.math("ADD", g.wave(g.vec(1, 1), 420.0, "X", 2.5), g.wave(g.vec(1, 1), 420.0, "Y", 2.5))
    fuzz = g.noise(g.vec(1, 1), 220.0, 6.0, 0.7)
    blot = g.noise(g.vec(1, 1), 5.0, 6.0, 0.6, 0.4)
    stain = g.ramp(g.noise(g.vec(1, 1, 6, 2), 3.5, 8.0, 0.65, 0.4), [(0.52, 0.0), (0.68, 1.0)])
    mud = g.ramp(g.noise(g.vec(1, 1, 1, 8), 11.0, 8.0, 0.7), [(0.5, 0.0), (0.7, 1.0)])
    cloth = g.mixc(blot, lin((92, 83, 68)), lin((70, 63, 51)))
    cloth = g.mixc(g.math("MULTIPLY", fuzz, 0.3), cloth, lin((60, 54, 44)))
    cloth = g.mixc(g.math("MULTIPLY", stain, 0.8), cloth, lin((62, 50, 35)))
    cloth = g.mixc(g.math("MULTIPLY", mud, 0.9), cloth, lin((40, 36, 30)))
    ch = g.math("ADD", g.math("MULTIPLY", weave, 0.35), g.math("MULTIPLY", fuzz, 0.25))
    leather = g.mixc(g.noise(g.vec(1, 1), 30.0, 6.0, 0.6), lin((48, 33, 24)), lin((70, 48, 32)))
    scuff = g.ramp(g.noise(g.vec(1, 1, 2, 2), 80.0, 6.0, 0.7), [(0.6, 0.0), (0.75, 1.0)])
    leather = g.mixc(scuff, leather, lin((92, 74, 56)))
    lh = g.math("MULTIPLY", g.voronoi(g.vec(1, 1), 160.0), 0.5)
    col = g.mixc(right, cloth, leather)
    height = g.mixf(right, ch, lh)
    rough = g.mixf(right, g.math("ADD", 0.86, g.math("MULTIPLY", fuzz, 0.1)), g.mixf(scuff, 0.55, 0.75))
    ao = g.mixf(right, g.math("ADD", 0.72, g.math("MULTIPLY", weave, 0.14)), 0.9)
    return g.finish(col, height, rough, 0.0, ao, 0.13)


def _sep_u(self):
    s = self.n("ShaderNodeSeparateXYZ")
    self.link(self.uv, s.inputs[0])
    return s.outputs[0]


G.sep_u = _sep_u
BUILD = {"rusty_iron": build_rusty_iron, "bone": build_bone, "wet_wood": build_wet_wood, "dirty_cloth": build_dirty_cloth}


def bake_set(root, name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 4
    sc.cycles.use_denoising = False
    bpy.ops.mesh.primitive_plane_add(size=1.0, location=(0.5, 0.5, 0.0))
    ob = bpy.context.active_object
    mat = bpy.data.materials.new(name)
    ob.data.materials.append(mat)
    g = G(mat)
    outs = BUILD[name](g)
    folder = os.path.join(root, PROPS, TARGET[name], "textures")
    os.makedirs(folder, exist_ok=True)
    tex = g.n("ShaderNodeTexImage")
    g.nt.nodes.active = tex
    for key, data in (("diff", False), ("arm", True), ("nor", True)):
        img = bpy.data.images.new(f"{name}_{key}", RES, RES, alpha=False, is_data=data, float_buffer=(key == "nor"))
        if data:
            img.colorspace_settings.name = "Non-Color"
        tex.image = img
        g.link(outs[key], outs["out"].inputs["Surface"])
        bpy.ops.object.bake(type="EMIT", margin=0, use_clear=True)
        if key == "nor":
            img = height_to_normal(img, g.slope)
        suffix = {"diff": "diff", "arm": "arm", "nor": "nor_gl"}[key]
        img.filepath_raw = os.path.join(folder, f"{name}_{suffix}_1k.png")
        img.file_format = "PNG"
        img.save()
        print("baked", img.filepath_raw)


def height_to_normal(himg, slope):
    """Tangent-space OpenGL normal map (green = +V) from a baked height field.
    The gradient is scaled so the X/Y components have standard deviation `slope`."""
    h = np.empty(RES * RES * 4, dtype=np.float32)
    himg.pixels.foreach_get(h)
    h = h.reshape(RES, RES, 4)[:, :, 0]          # row 0 is the bottom of the image (v = 0)
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5
    k = slope / max(1e-6, float(np.sqrt((dx.std() ** 2 + dy.std() ** 2) * 0.5)))
    n = np.dstack((-dx * k, -dy * k, np.ones_like(h)))
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    out = bpy.data.images.new(himg.name + "_n", RES, RES, alpha=False, is_data=True)
    out.colorspace_settings.name = "Non-Color"
    px = np.dstack((n * 0.5 + 0.5, np.ones_like(h))).astype(np.float32)
    out.pixels.foreach_set(px.ravel())
    return out


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    root = argv[0]
    for s in (argv[1:] or list(BUILD)):
        bake_set(root, s)
