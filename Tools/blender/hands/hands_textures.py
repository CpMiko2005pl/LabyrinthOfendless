# First-person arms, step 4: game meshes and 2K PBR maps for the hands and the sleeves.
#   blender -b --factory-startup --python hands_textures.py -- arms=<dressed.blend> scans=<dir> skin=<MakeHuman skin png> tex=<out dir> out=<final.blend> [size=2048]
# Sources, all CC0: MakeHuman "middleage_caucasian_male" skin (photographs), Poly Haven denim_fabric_06
# (the cloth), leather_white (skin grain) and brown_mud_03 (dirt). Nothing is painted: the scans are
# only mixed, masked by the mesh's own hollows, and baked to one atlas per material.
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector

A = dict(a.split("=", 1) for a in sys.argv[sys.argv.index("--") + 1:])
SIZE = int(A.get("size", "2048")); T = A["scans"] + "/"; OUT = A["tex"] + "/"; os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=A["arms"])
scene = bpy.context.scene; B = bpy.data.objects["Arms"].data.bones
skin, sleeves = bpy.data.objects["Skin"], bpy.data.objects["Sleeves"]

# ---------- hand mesh: only what can show under the cuff, one subdivision ----------
bm = bmesh.new(); bm.from_mesh(skin.data)
drop = []
for f in bm.faces:
    c = f.calc_center_median(); s = "l" if c.x > 0 else "r"
    w, e = B["hand_" + s].head_local, B["lowerarm_" + s].head_local
    if (c - w).dot((e - w).normalized()) > 0.065: drop.append(f)
bmesh.ops.delete(bm, geom=drop, context="FACES"); bm.to_mesh(skin.data); bm.free()
bpy.context.view_layer.objects.active = skin; skin.select_set(True)
m = skin.modifiers.new("Sub", "SUBSURF"); m.levels = 1; bpy.ops.object.modifier_move_to_index(modifier="Sub", index=0); bpy.ops.object.modifier_apply(modifier="Sub")
me = skin.data
uv = me.uv_layers.new(name="UVMap"); src = me.uv_layers["MakeHuman"]
for i in range(len(uv.data)): uv.data[i].uv = src.data[i].uv
me.uv_layers.active = uv; uv.active_render = True
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT")
bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(rotate=True, margin=0.006); bpy.ops.object.mode_set(mode="OBJECT")
q = np.array([d.uv[:] for d in me.uv_layers["UVMap"].data]); print("hand uv", q.min(0), q.max(0))

# Nail edges and finger tips hold the dirt: a mask from the position along the last phalanx.
nail = me.attributes.new("Nail", "FLOAT", "POINT"); edge = me.attributes.new("NailDirt", "FLOAT", "POINT")
def sm(x, a, b): t = min(1, max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t)
names = {g.index: g.name for g in skin.vertex_groups}
for v in me.vertices:
    if not v.groups: continue
    n = names[max(v.groups, key=lambda g: g.weight).group]
    if "_03_" not in n: continue
    b = B[n]; p = b.matrix_local.inverted() @ v.co; z = (b.matrix_local.to_3x3().inverted() @ v.normal).z; t = p.y / b.length
    nail.data[v.index].value = sm(z, 0.35, 0.7) * sm(t, 0.35, 0.5)
    edge.data[v.index].value = sm(t, 0.80, 0.97) * sm(z, -0.45, 0.2)
print("hand quads", len(me.polygons))

# ---------- baking ----------
scene.render.engine = "CYCLES"; scene.cycles.samples = 24; scene.render.bake.margin = 12; scene.render.bake.use_selected_to_active = False
try:
    cp = bpy.context.preferences.addons["cycles"].preferences; cp.compute_device_type = "OPTIX"; cp.get_devices()
    for d in cp.devices: d.use = True
    scene.cycles.device = "GPU"
except Exception as e: print("cpu", e)
scene.world = scene.world or bpy.data.worlds.new("w")

class Mat:
    def __init__(self, ob, name):
        self.m = bpy.data.materials.new(name); self.m.use_nodes = True; self.t = self.m.node_tree
        ob.data.materials.clear(); ob.data.materials.append(self.m); self.t.nodes.clear(); self.out = self.n("ShaderNodeOutputMaterial")
    def n(self, kind, _in=None, **kw):
        x = self.t.nodes.new(kind)
        for k, v in kw.items(): setattr(x, k, v)
        for k, v in (_in or {}).items():
            if hasattr(v, "node"): self.t.links.new(v, x.inputs[k])
            else: x.inputs[k].default_value = v
        return x
    def img(self, path, vec, scale=1.0, data=False, box=False):
        mp = self.n("ShaderNodeMapping", {"Vector": vec, "Scale": (scale,) * 3})
        i = self.n("ShaderNodeTexImage", {"Vector": mp.outputs[0]}); i.image = bpy.data.images.load(path, check_existing=True)
        if data: i.image.colorspace_settings.name = "Non-Color"
        if box: i.projection = "BOX"; i.projection_blend = 0.35
        return i.outputs[0]
    def mul(self, a, b, op="MULTIPLY"):
        x = self.n("ShaderNodeMath", operation=op); 
        for s, v in ((0, a), (1, b)):
            if hasattr(v, "node"): self.t.links.new(v, x.inputs[s])
            else: x.inputs[s].default_value = v
        return x.outputs[0]
    def ramp(self, f, a, b, lo=0.0, hi=1.0): return self.n("ShaderNodeMapRange", {"Value": f, "From Min": a, "From Max": b, "To Min": lo, "To Max": hi}, interpolation_type="SMOOTHSTEP").outputs[0]
    def mix(self, f, a, b, blend="MIX"):
        x = self.n("ShaderNodeMix", data_type="RGBA", blend_type=blend); 
        for s, v in ((0, f), (6, a), (7, b)):
            if hasattr(v, "node"): self.t.links.new(v, x.inputs[s])
            else: x.inputs[s].default_value = v
        return x.outputs[2]
    def bw(self, c): return self.n("ShaderNodeRGBToBW", {"Color": c}).outputs[0]

def bake(ob, mat, kind, name, color=None, normal=None, srgb=True):
    im = bpy.data.images.new(name, SIZE, SIZE, float_buffer=False); im.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
    t = mat.n("ShaderNodeTexImage"); t.image = im; mat.t.nodes.active = t
    if kind == "EMIT": s = mat.n("ShaderNodeEmission", {"Color": color})
    else: s = mat.n("ShaderNodeBsdfDiffuse", {"Normal": normal} if normal else None)
    mat.t.links.new(s.outputs[0], mat.out.inputs[0])
    for o in scene.objects: o.select_set(o is ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.bake(type=kind)
    a = np.empty(SIZE * SIZE * 4, np.float32); im.pixels.foreach_get(a); mat.t.nodes.remove(t); bpy.data.images.remove(im)
    return a.reshape(SIZE, SIZE, 4)
def save(a, name, fmt, srgb):
    im = bpy.data.images.new(name, SIZE, SIZE, alpha=fmt == "PNG"); im.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
    im.alpha_mode = "CHANNEL_PACKED"; im.pixels.foreach_set(a.astype(np.float32).ravel()); im.file_format = fmt
    im.filepath_raw = OUT + name + (".png" if fmt == "PNG" else ".jpg"); im.save(quality=93) if fmt == "JPEG" else im.save()
    print(name, [round(float(x), 3) for x in a[..., :3].reshape(-1, 3).mean(0)])

def finish(ob, M, prefix, colour, rough, normal):
    ao = bake(ob, M, "AO", "ao", srgb=False)[..., 0]
    col = bake(ob, M, "EMIT", "c", color=colour); col[..., 3] = 1; save(col, prefix + "_Albedo", "JPEG", True)
    r = bake(ob, M, "EMIT", "r", color=rough, srgb=False)[..., 0]
    n = bake(ob, M, "NORMAL", "n", normal=normal, srgb=False); n[..., 3] = 1; save(n, prefix + "_Normal", "PNG", False)
    mask = np.zeros_like(col); mask[..., 1] = ao; mask[..., 3] = 1 - r; save(mask, prefix + "_Mask", "PNG", False)      # R metallic, G occlusion, A smoothness
    print(prefix, "roughness", round(float(r.mean()), 3), "ao", round(float(ao.mean()), 3))

# Skin
M = Mat(skin, "Hands"); mh = M.n("ShaderNodeUVMap", uv_map="MakeHuman").outputs[0]; pos = M.n("ShaderNodeTexCoord").outputs["Object"]
photo = M.img(A["skin"], mh); grain = M.bw(M.img(T + "leather_white_Displacement.jpg", pos, 1 / 0.055, True, True))
mud = M.img(T + "brown_mud_03_Diffuse.jpg", pos, 1 / 0.22, box=True); mudh = M.bw(M.img(T + "brown_mud_03_Displacement.jpg", pos, 1 / 0.16, True, True))
point = M.n("ShaderNodeNewGeometry").outputs["Pointiness"]
hollow = M.ramp(point, 0.505, 0.44); nails = M.n("ShaderNodeAttribute", attribute_name="Nail").outputs["Fac"]; under = M.n("ShaderNodeAttribute", attribute_name="NailDirt").outputs["Fac"]
lum = M.bw(photo)
tone = M.n("ShaderNodeHueSaturation", {"Saturation": 0.92, "Value": 0.80, "Color": M.n("ShaderNodeGamma", {"Color": photo, "Gamma": 1.35}).outputs[0]}).outputs[0]
smear = M.mul(M.ramp(mudh, 0.38, 0.85), 0.42)
grime = M.mul(M.mul(M.mul(hollow, M.ramp(mudh, 0.2, 0.6, 0.35, 0.85), "MULTIPLY"), smear, "MAXIMUM"), M.mul(under, M.ramp(mudh, 0.15, 0.5, 0.55, 0.95)), "MAXIMUM")
dirt = M.mix(1.0, M.n("ShaderNodeHueSaturation", {"Saturation": 0.8, "Value": 0.62, "Color": mud}).outputs[0], tone, "MULTIPLY")
dark = M.mix(under, dirt, (0.020, 0.015, 0.011, 1))
colour = M.mix(grime, tone, dark)
rough = M.mul(M.mul(M.ramp(grain, 0.2, 0.8, 0.60, 0.48), M.mul(nails, 0.14), "SUBTRACT"), M.mul(grime, 0.28), "ADD")
b1 = M.n("ShaderNodeBump", {"Height": lum, "Strength": 1.0, "Distance": 0.0022})
gr = M.mul(grain, M.mul(1.0, M.mul(nails, 0.9), "SUBTRACT"))
b2 = M.n("ShaderNodeBump", {"Height": gr, "Strength": 1.0, "Distance": 0.00045, "Normal": b1.outputs[0]})
finish(skin, M, "Hands", colour, rough, b2.outputs[0])

# Jacket
M = Mat(sleeves, "Sleeves"); fab = M.n("ShaderNodeUVMap", uv_map="Fabric").outputs[0]; pos = M.n("ShaderNodeTexCoord").outputs["Object"]; k = 1 / 0.254
cloth = M.img(T + "denim_fabric_06_Diffuse.jpg", fab, k); point = M.n("ShaderNodeNewGeometry").outputs["Pointiness"]
mud = M.img(T + "brown_mud_03_Diffuse.jpg", pos, 1 / 0.5, box=True); mudh = M.bw(M.img(T + "brown_mud_03_Displacement.jpg", pos, 1 / 0.35, True, True))
along = M.n("ShaderNodeSeparateXYZ", {0: fab}).outputs[1]
base = M.mix(1.0, M.n("ShaderNodeHueSaturation", {"Saturation": 0.30, "Value": 1.75, "Color": cloth}).outputs[0], (1.0, 0.93, 0.80, 1), "MULTIPLY")
worn = M.mul(M.ramp(point, 0.515, 0.64), 0.30)                                # threads rubbed pale on the ridges and the cuff's edge
base = M.mix(worn, base, M.n("ShaderNodeHueSaturation", {"Saturation": 0.6, "Value": 2.6, "Color": base}).outputs[0])
near = M.ramp(along, 0.22, 0.43, 0.10, 0.62)                                   # dirtier towards the hand
stain = M.mul(M.ramp(mudh, 0.36, 0.68), near)
base = M.mix(stain, base, M.n("ShaderNodeHueSaturation", {"Saturation": 0.75, "Value": 0.55, "Color": mud}).outputs[0])
base = M.mix(M.mul(M.ramp(point, 0.49, 0.40), 0.45), base, M.mix(1.0, base, (0.35, 0.32, 0.30, 1), "MULTIPLY"))
rough = M.mul(M.bw(M.img(T + "denim_fabric_06_Rough.jpg", fab, k, True)), 0.86, "MAXIMUM")
nm = M.n("ShaderNodeNormalMap", {"Color": M.img(T + "denim_fabric_06_nor_gl.jpg", fab, k, True), "Strength": 1.2}, uv_map="Fabric").outputs[0]
bump = M.n("ShaderNodeBump", {"Height": M.mul(mudh, near), "Strength": 0.5, "Distance": 0.0008, "Normal": nm})
sleeves.data.uv_layers.active = sleeves.data.uv_layers["UVMap"]; sleeves.data.uv_layers["UVMap"].active_render = True
finish(sleeves, M, "Sleeves", base, rough, bump.outputs[0])

for ob, extra in ((skin, "MakeHuman"), (sleeves, "Fabric")):
    ob.data.uv_layers.remove(ob.data.uv_layers[extra])
bpy.ops.wm.save_as_mainfile(filepath=A["out"])
