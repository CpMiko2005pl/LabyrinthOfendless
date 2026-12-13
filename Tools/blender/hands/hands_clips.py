# First-person arms, step 5: poses and the reload as clips, control renders through the game's camera,
# and the FBX for Unity.
#   blender -b --factory-startup --python hands_clips.py -- arms=<final.blend> grip=<grip.json>
#       [fbx=<out.fbx>] [shots=<dir> maps=<texture dir> views=hold,aim,reload:0.55]
# Everything is stored in the pistol's space, because the arms hang under the moving pistol. The
# poses below are the ones PistolViewModel.cs gives the pistol in front of the camera (same numbers:
# change them in both places); the elbows hang where a body has them.
import bpy, sys, os, json, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from handkit import *
from mathutils import Quaternion

A = dict(a.split("=", 1) for a in sys.argv[sys.argv.index("--") + 1:])
FPS, RELOAD = 30, 1.9
C = Matrix(((-1, 0, 0), (0, 0, -1), (0, 1, 0)))                          # Unity axes to ours
def V3(x, y, z): return C @ Vector((x, y, z))
def unity(pos, e):
    """A Unity position and Euler angles (z, x, y order) as a matrix in our space."""
    x, y, z = (math.radians(a) for a in e)
    r = Matrix.Rotation(y, 3, "Y") @ Matrix.Rotation(x, 3, "X") @ Matrix.Rotation(z, 3, "Z")
    return Matrix.Translation(V3(*pos)) @ (C @ r @ C.transposed()).to_4x4()

# ---------- poses of the pistol in front of the camera (PistolViewModel.cs) ----------
HIP = unity((0.125, -0.190, 0.37), (3, -7, -2))
AIM = unity((0.0, -0.0976, 0.34 + 0.0078), (0, 0, 0))
SPRINT = unity((0.09, -0.235, 0.36), (28, -40, 8))
RELOAD_POSE = unity((0.055, -0.115, 0.39), (-16, -12, -24))
CHECK = unity((0.03, -0.130, 0.34), (-16, 22, -52))
def after(m, push, e): return Matrix.Translation(V3(*push)) @ m @ unity((0, 0, 0), e)
MELEE = after(HIP, (-0.03, 0.06, 0.14), (-40, 0, -25))
WALL = after(HIP, (0, -0.05, -0.12), (35, 0, 0))

bpy.ops.wm.open_mainfile(filepath=A["arms"])
scene = bpy.context.scene; scene.render.fps = FPS
arm = bpy.data.objects["Arms"]; B = arm.data.bones; grip = json.load(open(A["grip"]))
pistol = load_pistol(); mag_part = next(p for p in pistol if "Magazine" in p.name)

bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode="EDIT")
eb = arm.data.edit_bones.new("Magazine"); eb.head, eb.tail = (0, 0, 0), (0, -0.05, 0); eb.use_deform = False
bpy.ops.object.mode_set(mode="OBJECT"); B = arm.data.bones
SIDES = {"r": 1, "l": -1}; STRAIGHT = 0.45
ARMLEN = {s: ((B["lowerarm_" + s].head_local - B["upperarm_" + s].head_local).length, (B["hand_" + s].head_local - B["lowerarm_" + s].head_local).length) for s in "lr"}
REST = {b.name: b.matrix_local.copy() for b in B}
for b in arm.pose.bones: b.rotation_mode = "QUATERNION"

def basis(y, z):
    y = y.normalized(); z = (z - y * z.dot(y)).normalized(); return Matrix((y.cross(z), y, z)).transposed()

def solve_arm(side, hand, cam, straight):
    """Upper and lower arm for a hand matrix in pistol space; cam is the pistol in camera space."""
    inv = cam.inverted(); k = SIDES[side]; a, b = ARMLEN[side]; W = hand.to_translation(); along = hand.to_3x3().col[1].normalized()
    # The forearm mostly carries on the line of the hand and is drawn towards where an elbow hangs.
    rest = (W - inv @ V3(0.30 * k, -0.40, 0.02)).normalized(); f = (along * straight + rest * (1 - straight)).normalized(); E = W - f * b
    S = E + (inv @ V3(0.20 * k, -0.22, -0.12) - E).normalized() * a; hz = hand.to_3x3().col[2]
    low = basis(f, hz); bend = math.degrees(f.angle(hand.to_3x3().col[1]))
    up = basis(E - S, low.col[2])
    return Matrix.Translation(S) @ up.to_4x4(), Matrix.Translation(E) @ low.to_4x4(), bend

def put(pose, cam, fingers, frame=None, mag=None, straight=STRAIGHT):
    """pose: hand matrices by side; fingers: rotations by side. Returns the wrist bends in degrees."""
    bends = []
    for s in "rl":
        up, lo, bend = solve_arm(s, pose[s], cam, straight); bends.append(round(bend))
        chain = {"upperarm_" + s: up, "lowerarm_" + s: lo, "hand_" + s: pose[s]}; parent = None
        for n, m in chain.items():
            p = arm.pose.bones[n]
            p.matrix_basis = (REST[n].inverted() @ m) if parent is None else ((REST[parent].inverted() @ REST[n]).inverted() @ (chain[parent].inverted() @ m))
            parent = n
        for j, q in fingers[s].items(): arm.pose.bones[f"{j}_{s}"].rotation_quaternion = q
    arm.pose.bones["Magazine"].matrix_basis = REST["Magazine"].inverted() @ (mag or Matrix()) @ REST["Magazine"]
    if frame is not None:
        for p in arm.pose.bones:
            p.keyframe_insert("rotation_quaternion", frame=frame)
            if p.parent is None or p.name.startswith(("lowerarm", "hand")): p.keyframe_insert("location", frame=frame)
    return bends

def gq(name): return {j: Quaternion(q) for j, q in grip[name]["rot"].items()}
def gm(name): return Matrix(grip[name]["hand"])
HOLD = {"r": gm("right"), "l": gm("left")}; FIN = {"r": gq("right"), "l": gq("left")}

def action(name):
    arm.animation_data_create(); act = bpy.data.actions.new(name); arm.animation_data.action = act; act.use_fake_user = True; return act
clips = {}
def still(name, cam, fingers=FIN, hands=HOLD, mag=None, straight=STRAIGHT):
    act = action(name)
    for f in (0, 1): bends = put(hands, cam, fingers, f, mag, straight)
    clips[name] = (act, cam, 1); print(f"{name}: wrist bends right {bends[0]}, left {bends[1]}")

def bent(fingers, side, **deg):
    """Copy of a finger pose with some joints closed further (degrees)."""
    out = {s: dict(q) for s, q in fingers.items()}
    for j, d in deg.items(): out[side][j] = out[side][j] @ rot(d).to_quaternion()
    return out

still("Hold", HIP); still("Aim", AIM, straight=0.15); still("Sprint", SPRINT); still("Melee", MELEE); still("Wall", WALL)
still("Trigger", HIP, bent(FIN, "r", index_02=7, index_03=9))
UPWAY = Vector((0, -0.30, 0.954)).normalized()
pulled = Matrix.Translation(-UPWAY * 0.045)
still("Check", CHECK, {"r": FIN["r"], "l": gq("magazine")}, {"r": HOLD["r"], "l": pulled @ gm("magazine")}, pulled)

# ---------- reload ----------
def lerp(a, b, t):
    la, qa, _ = a.decompose(); lb, qb, _ = b.decompose()
    return Matrix.Translation(la.lerp(lb, t)) @ qa.slerp(qb, t).to_matrix().to_4x4()
def ease(t): return t * t * (3 - 2 * t)
def reload_clip(name, seconds, empty):
    cam = RELOAD_POSE; inv = cam.inverted(); hold, push, carry = HOLD["l"], gm("push"), gm("magazine")
    at = lambda d: Matrix.Translation(-UPWAY * d)                           # magazine below its seat by d metres
    belt = inv @ Matrix.Translation(V3(-0.13, -0.50, 0.20)) @ Matrix.Rotation(math.radians(20), 4, "X")
    away = inv.to_3x3() @ V3(-0.055, -0.085, -0.01)
    pocket = belt @ Matrix.Translation(-carry.to_translation())            # the new magazine, still out of sight
    tilt = Matrix.Rotation(math.radians(-14), 4, "X")
    low = Matrix.Translation(inv.to_3x3() @ V3(-0.05, -0.02, 0)) @ at(0.135) @ tilt
    key = [(0.00, hold, "left"), (0.05, hold, "left"), (0.14, Matrix.Translation(away) @ hold, "open"), (0.32, pocket @ carry, "open"), (0.42, pocket @ carry, "magazine"),
           (0.535, low @ carry, "magazine"), (0.585, at(0.085) @ carry, "magazine"), (0.625, at(0.030) @ lerp(carry, push, 0.7), "half"), (0.65, push, "push"), (0.69, push, "push")]
    if empty: key += [(0.80, lerp(hold, Matrix.Translation(away * 0.12) @ hold, 1), "thumbup"), (0.845, hold, "thumbup"), (0.875, hold, "thumbdown"), (0.94, hold, "left"), (1.0, hold, "left")]
    else: key += [(0.77, Matrix.Translation(away * 0.45) @ hold, "open"), (0.90, hold, "left"), (1.0, hold, "left")]
    L = gq("left"); opened = {j: q @ rot(-3 if j[0] == "t" else -14 if j[-1] == "1" else -10).to_quaternion() for j, q in L.items()}
    half = {j: gq("magazine")[j].slerp(gq("push")[j], 0.7) for j in L}
    sets = {"left": L, "open": opened, "magazine": gq("magazine"), "push": gq("push"), "half": half,
            "thumbup": bent({"l": L}, "l", thumb_01=-13, thumb_02=-8)["l"], "thumbdown": bent({"l": L}, "l", thumb_01=3, thumb_02=2)["l"]}
    magkeys = [(0.42, pocket), (0.535, low), (0.585, at(0.085)), (0.65, at(0.0))]
    act = action(name); n = round(seconds * FPS)
    for f in range(n + 1):
        p = f / n; i = max(k for k in range(len(key)) if key[k][0] <= p); j = min(i + 1, len(key) - 1)
        t = 0 if i == j else (p - key[i][0]) / (key[j][0] - key[i][0])
        # Slow at both ends of a rest, straight through the points passed on the way.
        stop = lambda k: k == 0 or k == len(key) - 1 or key[k][0] in (0.05, 0.32, 0.42, 0.65, 0.69, 0.90, 0.845, 0.94)
        e = ease(t) if stop(i) and stop(j) else t * t * (2 - t) if stop(i) else t + t * t - t ** 3 if stop(j) else t
        hand = lerp(key[i][1], key[j][1], e); a, b = sets[key[i][2]], sets[key[j][2]]
        L2 = {k: a[k].slerp(b[k], e) for k in a}
        R2 = dict(FIN["r"])
        press = max(0, 1 - abs(p - 0.275) / 0.05)                          # the thumb finds the magazine catch
        R2["thumb_01"] = R2["thumb_01"] @ rot(9 * press).to_quaternion(); R2["index_02"] = R2["index_02"] @ rot(-9 * min(1, p / 0.08) * min(1, (1 - p) / 0.08)).to_quaternion()
        if p < 0.285: m = Matrix()
        elif p < 0.42:
            s = (p - 0.285) * seconds; m = at(0.35 * s + 4.9 * s * s)
        else:
            i2 = max(k for k in range(len(magkeys)) if magkeys[k][0] <= p); j2 = min(i2 + 1, len(magkeys) - 1)
            m = magkeys[i2][1] if i2 == j2 else hand @ carry.inverted() if p <= 0.585 else at(0.085 * (1 - ease((p - 0.585) / 0.065)))
        put({"r": HOLD["r"], "l": hand}, cam, {"r": R2, "l": L2}, f, m)
    clips[name] = (act, cam, n); print(name, n, "frames")
reload_clip("Reload", RELOAD, False); reload_clip("ReloadEmpty", RELOAD + 0.35, True)
for act, _, _ in clips.values():
    for layer in act.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                for fc in bag.fcurves:
                    for k in fc.keyframe_points: k.interpolation = "LINEAR"

# ---------- FBX ----------
if "fbx" in A:
    for o in scene.objects: o.select_set(o.name in ("Arms", "Skin", "Sleeves"))
    for tr in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(tr)
    arm.animation_data.action = None
    for n, (act, _, end) in clips.items():
        tr = arm.animation_data.nla_tracks.new(); tr.name = n; s = tr.strips.new(n, 0, act); s.name = n
        if not s.action_slot and len(act.slots): s.action_slot = act.slots[0]
    for o in pistol: o.hide_set(True)
    bpy.ops.export_scene.fbx(filepath=A["fbx"], use_selection=True, object_types={"ARMATURE", "MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
        use_mesh_modifiers=False, mesh_smooth_type="OFF", add_leaf_bones=False, use_armature_deform_only=False, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, use_tspace=False, path_mode="STRIP")
    for tr in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(tr)
    for o in pistol: o.hide_set(False)
    print("fbx", os.path.getsize(A["fbx"]) // 1024, "KB")

# ---------- control renders ----------
if "shots" in A:
    def material(name, col, nor, mask=None, gamma=1.0, rough=None, metal=None, tint=None):
        m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; P = t.nodes["Principled BSDF"]
        def img(path, data):
            i = t.nodes.new("ShaderNodeTexImage"); i.image = bpy.data.images.load(path, check_existing=True)
            if data: i.image.colorspace_settings.name = "Non-Color"
            return i
        t.links.new(img(col, False).outputs[0], P.inputs["Base Color"])
        nm = t.nodes.new("ShaderNodeNormalMap"); t.links.new(img(nor, True).outputs[0], nm.inputs["Color"]); t.links.new(nm.outputs[0], P.inputs["Normal"])
        if mask:
            iv = t.nodes.new("ShaderNodeInvert"); t.links.new(img(mask, True).outputs[1], iv.inputs["Color"]); t.links.new(iv.outputs[0], P.inputs["Roughness"])
        if rough: t.links.new(img(rough, True).outputs[0], P.inputs["Roughness"])
        if metal: t.links.new(img(metal, True).outputs[0], P.inputs["Metallic"])
        return m
    M = A["maps"] + "/"; D = PISTOL + "Textures/Pistol_2/Pistol_2_"
    for n in ("Hands", "Sleeves"):
        o = bpy.data.objects["Skin" if n == "Hands" else n]; o.data.materials.clear(); o.data.materials.append(material(n, M + n + "_Albedo.jpg", M + n + "_Normal.png", M + n + "_Mask.png"))
    gun = material("gun", D + "Albedo.png", D + "Normal.png", rough=D + "Roughness.png", metal=D + "Metalness.png")
    for o in pistol: o.data.materials.clear(); o.data.materials.append(gun)
    mag_rest = mag_part.matrix_world.copy()
    scene.render.engine = "BLENDER_EEVEE"; scene.render.resolution_x, scene.render.resolution_y = 960, 540
    scene.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("sky"); scene.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.16, 0.175, 0.19, 1)
    cam = bpy.data.objects.new("eye", bpy.data.cameras.new("eye")); scene.collection.objects.link(cam); scene.camera = cam
    cam.data.sensor_fit = "VERTICAL"; cam.data.clip_start = 0.05
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 2.2; sun.data.angle = 0.3; scene.collection.objects.link(sun)
    for view in A.get("views", "Hold").split(","):
        name, _, at = view.partition(":"); act, pose, n = clips[name]
        arm.animation_data.action = act
        if len(act.slots): arm.animation_data.action_slot = act.slots[0]
        scene.frame_set(round(float(at or 0) * n)); bpy.context.view_layer.update()
        mag_part.matrix_world = arm.matrix_world @ arm.pose.bones["Magazine"].matrix @ REST["Magazine"].inverted() @ mag_rest
        inv = pose.inverted()
        cam.matrix_world = inv @ Matrix((( -1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
        cam.data.angle_y = math.radians(55 if name == "Aim" else 70)
        sun.matrix_world = inv @ Vector((0.5, 0.35, 1.0)).to_track_quat("Z", "Y").to_matrix().to_4x4()
        scene.render.filepath = f"{A['shots']}/{name}_{at or 0}.png"; bpy.ops.render.render(write_still=True)
