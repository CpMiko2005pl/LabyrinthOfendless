import json, sys, os
S = sys.argv[1]; sex = sys.argv[2]; mode = sys.argv[3]; texroot = sys.argv[4] if len(sys.argv) > 4 else None
U = S + "/x/ubc/Universal Base Characters[Standard]"; M = S + "/x/mcof/Modular Character Outfits - Fantasy[Standard]"
H = U + "/Hairstyles/Rigged to Head Bone/FBX (Unity)/"
male = sex == "Male"
def T(orig): return (texroot + "/" + os.path.basename(orig)) if texroot else orig
skin = "T_Superhero_Male_Ligh.png" if male else "T_Superhero_Female_Light_BaseColor.png"
tex = {
 "MI_Peasant": {"base": T(M + "/Textures/Peasant/T_Peasant_BaseColor.png"), "normal": T(M + "/Textures/Peasant/T_Peasant_Normal.png")},
 f"MI_Superhero_{sex}": {"base": T(U + "/Base Characters/Textures/" + skin), "normal": T(U + f"/Base Characters/Textures/Normals Unity - Godot/T_Superhero_{sex}_Normal.png"), "rough": T(U + f"/Base Characters/Textures/T_Superhero_{sex}_Roughness.png")},
 "MI_Eyes": {"base": T(U + "/Base Characters/Textures/T_Eye_Brown.png"), "normal": T(U + "/Base Characters/Textures/Normals Unity - Godot/T_Eye_Normal.png")},
 "MI_Hair_1": {"base": T(U + "/Hairstyles/Textures/T_Hair_1_BaseColor.png"), "normal": T(U + "/Hairstyles/Textures/Normals Unity - Godot/T_Hair_1_Normal.png")},
 "MI_Hair_2": {"base": T(U + "/Hairstyles/Textures/T_Hair_2_BaseColor.png"), "normal": T(U + "/Hairstyles/Textures/Normals Unity - Godot/T_Hair_2_Normal.png")},
}
hair = ["Hair_Buzzed", "Hair_SimpleParted", "Hair_Long", "Hair_Beard"] if male else ["Hair_BuzzedFemale", "Hair_Long", "Hair_Buns"]
cfg = {"base": U + f"/Base Characters/Unity/Superhero_{sex}_FullBody.fbx", "outfit": M + f"/Exports/FBX (Unity)/Outfits/{sex}_Peasant.fbx",
       "hair": [H + h + ".fbx" for h in hair], "tex": tex, "name": f"Peasant_{sex}"}
tag = f"{sex}_{mode}"
cfg["cut"] = {"head": float(os.environ.get("HEAD_T", "0.1")), "arm": float(os.environ.get("ARM_T", "0.2"))}
P = S + "/prev/"
if mode == "final":
    cfg["out_fbx"] = sys.argv[5]; cfg["previews"] = []
else:
    cfg["hide_in_preview"] = hair[1:3] if male else hair[0:1] + hair[2:3]
    nz = 1.50 if male else 1.43
    cfg["previews"] = [
     {"out": P + tag + "_neckf.png", "yaw": 0, "center": [0, 0, nz], "scale": 0.6, "res": [450, 450]},
     {"out": P + tag + "_neckb.png", "yaw": 180, "center": [0, 0, nz], "scale": 0.6, "res": [450, 450]},
     {"out": P + tag + "_poseb.png", "yaw": 160, "center": [0, 0, 1.3], "scale": 1.0, "res": [450, 450], "pose": 1},
    ]
out = S + f"/scripts/cfg_{tag}.json"
json.dump(cfg, open(out, "w", encoding="utf-8"), indent=1); print(out)
