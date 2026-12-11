# Builds one combined character FBX from CC0 Quaternius parts (outfit rig + base-body head/forearms + hair) and renders previews.
import bpy, bmesh, sys, os, json, math
from mathutils import Matrix, Vector

cfg = json.load(open(sys.argv[sys.argv.index("--")+1], encoding="utf-8"))
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
VL = bpy.context.view_layer

def imp(path):
    before = set(bpy.data.objects)
    bpy.ops.wm.fbx_import(filepath=path)
    VL.update()
    new = [o for o in bpy.data.objects if o not in before]
    return next(o for o in new if o.type == 'ARMATURE'), [o for o in new if o.type == 'MESH']

def keep_first_uv(o):
    uvs = o.data.uv_layers
    while len(uvs) > 1: uvs.remove(uvs[len(uvs) - 1])
    if len(uvs): uvs[0].name = "UVMap"

def cut_body(body, cut):
    names = {g.index: g.name for g in body.vertex_groups}
    ARMP = ('lowerarm_', 'hand_', 'index_', 'middle_', 'ring_', 'pinky_', 'thumb_')
    bm = bmesh.new(); bm.from_mesh(body.data)
    dl = bm.verts.layers.deform.active
    dele = []
    for v in bm.verts:
        d = v[dl]
        wh = sum(w for g, w in d.items() if names[g] in ('Head', 'neck_01'))
        wa = sum(w for g, w in d.items() if names[g].startswith(ARMP))
        if not (wh >= cut["head"] or wa >= cut["arm"]): dele.append(v)
    n0 = len(bm.verts)
    bmesh.ops.delete(bm, geom=dele, context='VERTS')
    print(f"CUT body verts {n0} -> {len(bm.verts)}")
    bm.to_mesh(body.data); bm.free()

def fit(src_arm, meshes, prim, label):
    """Pose src_arm so every bone sits on prim's rest pose, bake that shape into the meshes, drop src_arm."""
    offs = [((prim.matrix_world @ prim.data.bones[b.name].head_local) - (src_arm.matrix_world @ b.head_local)).length for b in src_arm.data.bones if b.name in prim.data.bones]
    print(f"FIT {label}: max rest offset before fit {max(offs):.4f} m")
    VL.objects.active = src_arm
    bpy.ops.object.mode_set(mode='EDIT')
    for eb in src_arm.data.edit_bones: eb.use_connect = False
    bpy.ops.object.mode_set(mode='OBJECT')
    inv = src_arm.matrix_world.inverted()
    for pb in src_arm.pose.bones:
        b2 = prim.data.bones.get(pb.name)
        if b2 is None: continue
        pb.matrix = inv @ prim.matrix_world @ b2.matrix_local
        VL.update()
    dg = bpy.context.evaluated_depsgraph_get()
    for o in meshes:
        nm = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
        nm.name = o.data.name + "_fit"
        mw = o.matrix_world.copy()
        for m in list(o.modifiers): o.modifiers.remove(m)
        o.data = nm; o.parent = None; o.matrix_world = mw
    bpy.data.objects.remove(src_arm)

prim, outfit = imp(cfg["outfit"])
for o in outfit:
    if o.data.shape_keys:
        print(f"   outfit mesh {o.name}: dropping shape keys {[k.name for k in o.data.shape_keys.key_blocks]}")
        o.shape_key_clear()
barm, base_meshes = imp(cfg["base"])
body = max(base_meshes, key=lambda o: len(o.data.vertices))
cut_body(body, cfg["cut"])
fit(barm, base_meshes, prim, "base body")
hair = []
for h in cfg.get("hair", []):
    a, ms = imp(h)
    fit(a, ms, prim, os.path.basename(h)); hair += ms
all_meshes = outfit + base_meshes + hair
VL.update()

# bake transforms: identity on every object, character facing -Y (Blender front = Unity +Z after export)
pw = prim.matrix_world
fwd = (pw @ prim.data.bones['ball_l'].head_local) - (pw @ prim.data.bones['foot_l'].head_local)
fix = Matrix.Rotation(math.pi, 4, 'Z') if fwd.y > 0 else Matrix.Identity(4)
print("FACING before bake: toe dir y =", round(fwd.y, 3), "-> rotate 180" if fwd.y > 0 else "-> keep")
for o in all_meshes:
    mw = o.matrix_world.copy(); o.parent = None
    o.data.transform(fix @ mw); o.matrix_world = Matrix.Identity(4)
    keep_first_uv(o)
prim.data.transform(fix @ prim.matrix_world); prim.matrix_world = Matrix.Identity(4)
VL.update()
for o in all_meshes:
    o.parent = prim; o.matrix_parent_inverse = Matrix.Identity(4)
    for m in list(o.modifiers):
        if m.type == 'ARMATURE': o.modifiers.remove(m)
    o.modifiers.new("Armature", 'ARMATURE').object = prim
VL.update()

# drop neck/shoulder skin that pokes out through the outfit (the cloth right behind it already covers the area)
from mathutils.bvhtree import BVHTree
vs, ps = [], []
for o in outfit:
    base = len(vs); vs += [v.co.copy() for v in o.data.vertices]; ps += [[base + i for i in poly.vertices] for poly in o.data.polygons]
bvh = BVHTree.FromPolygons(vs, ps)
headz = prim.data.bones['Head'].head_local.z
bm = bmesh.new(); bm.from_mesh(body.data); bm.normal_update()
names = {g.index: g.name for g in body.vertex_groups}; dl = bm.verts.layers.deform.active
dele = []
for v in bm.verts:
    if v.co.z >= headz: continue
    if sum(w for g, w in v[dl].items() if names[g].startswith(('lowerarm_', 'hand_', 'index_', 'middle_', 'ring_', 'pinky_', 'thumb_'))) > 0.05: continue
    hit = bvh.ray_cast(v.co - v.normal * 0.0005, -v.normal, cfg["cut"].get("poke", 0.02))
    if hit[0] is not None: dele.append(v)
print(f"POKE cleanup: removed {len(dele)} of {len(bm.verts)} body verts")
bmesh.ops.delete(bm, geom=dele, context='VERTS')
bm.to_mesh(body.data); bm.free()

# materials
def canon(m):
    c = bpy.data.materials.get(m.name.split('.')[0])
    return c if c else m
for o in all_meshes:
    for s in o.material_slots:
        if s.material: s.material = canon(s.material)
def load(p, noncolor=False):
    img = bpy.data.images.load(p, check_existing=True)
    if noncolor: img.colorspace_settings.name = 'Non-Color'
    return img
for name, t in cfg["tex"].items():
    m = bpy.data.materials.get(name)
    if not m: continue
    try: m.use_nodes = True
    except Exception: pass
    nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    if t.get('normal'):
        ti = nt.nodes.new('ShaderNodeTexImage'); ti.image = load(t['normal'], True)
        nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(ti.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    if t.get('rough'):
        tr = nt.nodes.new('ShaderNodeTexImage'); tr.image = load(t['rough'], True); nt.links.new(tr.outputs['Color'], bsdf.inputs['Roughness'])
    tb = nt.nodes.new('ShaderNodeTexImage'); tb.image = load(t['base']); nt.links.new(tb.outputs['Color'], bsdf.inputs['Base Color'])
    nt.nodes.active = tb

# one skinned mesh for body + outfit; hair pieces stay separate objects so they can be toggled per enemy
tgt = next((o for o in outfit if o.name.endswith("_Body")), outfit[0])
parts = [o for o in (outfit + base_meshes) if o != tgt]
with bpy.context.temp_override(active_object=tgt, object=tgt, selected_objects=[tgt] + parts, selected_editable_objects=[tgt] + parts):
    bpy.ops.object.join()
tgt.name = cfg["name"]; tgt.data.name = cfg["name"]
final = [tgt] + hair
used = set()
for o in final:
    o.data.calc_loop_triangles()
    co = [v.co for v in o.data.vertices]
    used |= {s.material.name for s in o.material_slots if s.material}
    print(f"FINAL {o.name} tris={len(o.data.loop_triangles)} verts={len(co)} z={min(c.z for c in co):.3f}..{max(c.z for c in co):.3f} x={min(c.x for c in co):.3f}..{max(c.x for c in co):.3f} mats={[s.material.name for s in o.material_slots]} uv={[u.name for u in o.data.uv_layers]}")
print("FINAL TOTAL TRIS", sum(len(o.data.loop_triangles) for o in final), "body+outfit only", len(tgt.data.loop_triangles), "MATERIALS", sorted(used))
print("BONES", len(prim.data.bones), "armature z top", round(max(b.tail_local.z for b in prim.data.bones), 3))

def rot_world(pb, axis, deg):
    h = pb.matrix.to_translation()
    pb.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-h) @ pb.matrix
    VL.update()

if cfg.get("previews"):
    scene.render.engine = 'BLENDER_WORKBENCH'
    sh = scene.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'
    w = bpy.data.worlds.new("w"); w.color = (0.35, 0.36, 0.38); scene.world = w
    cd = bpy.data.cameras.new("cam"); cd.type = 'ORTHO'; cam = bpy.data.objects.new("cam", cd); scene.collection.objects.link(cam); scene.camera = cam
    hide = set(cfg.get("hide_in_preview", []))
    for o in hair: o.hide_render = o.name in hide
    posed = False
    for p in cfg["previews"]:
        if p.get("pose") and not posed:
            pb = prim.pose.bones
            for side, sx in (('l', 1), ('r', -1)):
                s = 1 if pb['upperarm_' + side].matrix.to_translation().x > 0 else -1
                rot_world(pb['upperarm_' + side], 'Y', 65 * s)
                rot_world(pb['lowerarm_' + side], 'X', -70)
            rot_world(pb['thigh_l'], 'X', -50); rot_world(pb['calf_l'], 'X', 70)
            rot_world(pb['thigh_r'], 'X', 20); rot_world(pb['Head'], 'Z', 30)
            for f in ('index', 'middle', 'ring', 'pinky'):
                for i in ('01', '02', '03'):
                    b = pb[f + '_' + i + '_l']; ax = (b.matrix.to_3x3() @ Vector((1, 0, 0)))
                    rot_world(b, pb['hand_l'].matrix.to_3x3().col[2].normalized(), 60)
            posed = True
        cd.ortho_scale = p["scale"]
        ang = math.radians(p["yaw"]); c = Vector(p["center"]); dist = 5.0
        cam.location = c + Vector((math.sin(ang) * dist, -math.cos(ang) * dist, 0))
        cam.rotation_euler = (math.radians(90), 0, ang)
        scene.render.resolution_x, scene.render.resolution_y = p["res"]
        scene.render.filepath = p["out"]; scene.render.image_settings.file_format = 'PNG'
        bpy.ops.render.render(write_still=True)
    for b in prim.pose.bones: b.matrix_basis = Matrix.Identity(4)
    VL.update()

if cfg.get("out_fbx"):
    prim.name = "Armature"; prim.data.name = "Armature"
    for o in hair: o.hide_render = False
    with bpy.context.temp_override(selected_objects=[prim] + final, active_object=prim, object=prim):
        bpy.ops.export_scene.fbx(filepath=cfg["out_fbx"], use_selection=True, object_types={'ARMATURE', 'MESH'},
            apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', add_leaf_bones=False,
            bake_anim=False, path_mode='STRIP', use_armature_deform_only=False, mesh_smooth_type='OFF')
    print("EXPORTED", cfg["out_fbx"], os.path.getsize(cfg["out_fbx"]))
