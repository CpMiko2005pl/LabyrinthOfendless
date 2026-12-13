# First-person arms of the player, step 1: both bare arms cut from the MakeHuman base mesh (CC0),
# with its "game engine" finger rig. Repeatable:
#   blender -b --factory-startup --python hands_mesh.py -- src=<dir with the downloads> out=<arms.blend>
# Downloads (all CC0): base.obj (makehumancommunity/makehuman), rig.game_engine.json,
# weights.game_engine.json and *.target.gz (makehumancommunity/mpfb2).
# Space: metres, the player looks along -Y, up is +Z, his right hand is at -X (Unity: x, y, z = -X, Z, -Y).
import bpy, sys, json, gzip, math
from mathutils import Vector

A = dict(a.split("=", 1) for a in sys.argv[sys.argv.index("--") + 1:])
S = A["src"] + "/"
bpy.ops.wm.read_factory_settings(use_empty=True)

vs, uvs, faces, group = [], [], [], None
for line in open(S + "base.obj"):
    p = line.split()
    if not p: continue
    if p[0] == "v": vs.append(Vector(map(float, p[1:4])))
    elif p[0] == "vt": uvs.append(tuple(map(float, p[1:3])))
    elif p[0] == "g": group = p[1]
    elif p[0] == "f": faces.append((group, [tuple(int(x) - 1 for x in c.split("/")[:2]) for c in p[1:]]))

def target(name, k):
    for line in gzip.open(S + name + ".target.gz", "rt"):
        p = line.split()
        if len(p) == 4 and p[0][0] != "#":
            vs[int(p[0])] += k * Vector(map(float, p[1:]))
target("caucasian-male-young", 0.75)
target("caucasian-male-old", 0.25)
target("universal-male-young-averagemuscle-averageweight", 1.0)
target("universal-male-young-averagemuscle-minweight", 0.25)

cubes = {}
for g, f in faces:
    if g.startswith("joint-"): cubes.setdefault(g, set()).update(i for i, _ in f)
cubes = {g: sum((vs[i] for i in s), Vector()) / len(s) for g, s in cubes.items()}
rig = json.load(open(S + "rig.game_engine.json"))
rig = rig.get("bones", rig)
W = json.load(open(S + "weights.game_engine.json"))["weights"]
BONES = ["upperarm", "lowerarm", "hand"] + [f"{f}_0{i}" for f in ("thumb", "index", "middle", "ring", "pinky") for i in (1, 2, 3)]

def point(d):
    if d["strategy"] == "CUBE": return cubes[d["cube_name"]].copy()
    if d["strategy"] == "MEAN": return sum((vs[i] for i in d["vertex_indices"]), Vector()) / len(d["vertex_indices"])
    if d["strategy"] == "VERTEX": return vs[d["vertex_index"]].copy()
    raise Exception(d["strategy"])

tips = max((point(rig["middle_03_l"]["tail"]) - point(rig["hand_l"]["head"])).length, 1e-6)
K = float(A.get("handlen", "0.196")) / tips                  # wrist to fingertip of the middle finger
print("scale", K, "forearm", (point(rig["lowerarm_l"]["head"]) - point(rig["hand_l"]["head"])).length * K)
def conv(v): return Vector((v.x, -v.z, v.y)) * K             # MakeHuman: y up, faces +z

weights = {}
for b in BONES:
    for s in "lr":
        for i, w in W[f"{b}_{s}"]: weights.setdefault(i, {})[f"{b}_{s}"] = w
def arm_w(i): return sum(weights.get(i, {}).values())

arm = bpy.data.objects.new("Arms", bpy.data.armatures.new("Arms"))
bpy.context.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
for s in "lr":
    for b in BONES:
        n = f"{b}_{s}"; eb = arm.data.edit_bones.new(n)
        eb.head, eb.tail = conv(point(rig[n]["head"])), conv(point(rig[n]["tail"]))
        par = ({"upperarm": None, "lowerarm": "upperarm", "hand": "lowerarm"}[b] if "_" not in b
               else "hand" if b.endswith("1") else f"{b[:-1]}{int(b[-1]) - 1}")
        if par: eb.parent = arm.data.edit_bones[f"{par}_{s}"]
    # One clear convention instead of MakeHuman's rolls: every bone's Z points out of the back of the
    # hand (of the thumb: out of its nail), so a joint bends around its local X.
    H = arm.data.edit_bones
    across = (H[f"pinky_01_{s}"].head - H[f"index_01_{s}"].head).normalized()
    along = (H[f"middle_01_{s}"].head - H[f"hand_{s}"].head).normalized()
    back = along.cross(across).normalized() * (1 if s == "l" else -1)      # out of the back of the hand
    print(s, "across", across[:], "along", along[:], "back", back[:])
    for b in BONES:
        eb = H[f"{b}_{s}"]
        if b.startswith("thumb"):
            # The thumb flexes across the palm, towards the base of the little finger.
            d = (H[f"thumb_03_{s}"].tail - H[f"thumb_01_{s}"].head).normalized()
            to = (H[f"pinky_01_{s}"].head - H[f"thumb_02_{s}"].head); to = (to - d * to.dot(d)).normalized()
            eb.align_roll(-to)
        else:
            eb.align_roll(back)
bpy.ops.object.mode_set(mode="OBJECT")

keep = [f for g, f in faces if g == "body" and all(arm_w(i) > 0.5 for i, _ in f)]
ids = sorted({i for f in keep for i, _ in f}); remap = {i: n for n, i in enumerate(ids)}
me = bpy.data.meshes.new("Skin")
me.from_pydata([conv(vs[i]) for i in ids], [], [[remap[i] for i, _ in f] for f in keep])
uv = me.uv_layers.new(name="MakeHuman")
k = 0
for f in keep:
    for _, t in f: uv.data[k].uv = uvs[t]; k += 1
skin = bpy.data.objects.new("Skin", me); bpy.context.collection.objects.link(skin)
for n in [f"{b}_{s}" for s in "lr" for b in BONES]: skin.vertex_groups.new(name=n)
for i in ids:
    for n, w in weights[i].items(): skin.vertex_groups[n].add([remap[i]], w / arm_w(i), "REPLACE")
for p in me.polygons: p.use_smooth = True
skin.parent = arm
skin.modifiers.new("Armature", "ARMATURE").object = arm
me.update()
print("faces", len(keep), "wrist L", arm.data.bones["hand_l"].head_local[:], "shoulder", arm.data.bones["upperarm_l"].head_local[:])
bpy.ops.wm.save_as_mainfile(filepath=A["out"])
