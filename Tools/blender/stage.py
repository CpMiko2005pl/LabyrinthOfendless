import sys, os, shutil
from PIL import Image
S = sys.argv[1]
U = S + "/x/ubc/Universal Base Characters[Standard]"; M = S + "/x/mcof/Modular Character Outfits - Fantasy[Standard]"
A1 = S + "/x/ual1/Universal Animation Library[Standard]"; A2 = S + "/x/ual2/Universal Animation Library 2[Standard]"; PI = S + "/x/pistol"
ST = S + "/stage"
if os.path.isdir(ST): shutil.rmtree(ST)
C = ST + "/Characters/QuaterniusPeasant"; CT = C + "/Textures"; os.makedirs(CT)
def cp(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True); shutil.copyfile(src, dst)
def down(src, dst, size=2048):
    im = Image.open(src); 
    if max(im.size) > size: im = im.resize((size, size), Image.LANCZOS)
    im.save(dst, optimize=True)
for n in ["T_Peasant_BaseColor.png", "T_Peasant_2_BaseColor.png", "T_Peasant_3_BaseColor.png", "T_Peasant_Normal.png", "T_Peasant_ORM.png"]:
    down(M + "/Textures/Peasant/" + n, CT + "/" + n)
B = U + "/Base Characters/Textures/"
for n in ["T_Superhero_Male_Ligh.png", "T_Superhero_Male_Dark.png", "T_Superhero_Male_Roughness.png", "T_Superhero_Female_Light_BaseColor.png", "T_Superhero_Female_Dark_BaseColor.png", "T_Superhero_Female_Roughness.png", "T_Eye_Brown.png"]:
    cp(B + n, CT + "/" + n)
for n in ["T_Superhero_Male_Normal.png", "T_Superhero_Female_Normal.png", "T_Eye_Normal.png"]:
    cp(B + "Normals Unity - Godot/" + n, CT + "/" + n)
H = U + "/Hairstyles/Textures/"
for n in ["T_Hair_1_BaseColor.png", "T_Hair_2_BaseColor.png"]: cp(H + n, CT + "/" + n)
for n in ["T_Hair_1_Normal.png", "T_Hair_2_Normal.png"]: cp(H + "Normals Unity - Godot/" + n, CT + "/" + n)
AN = ST + "/Characters/Animations"
cp(A1 + "/Unity/UAL1_Standard.fbx", AN + "/UniversalAnimationLibrary/UAL1_Standard.fbx")
cp(A2 + "/Unity/UAL2_Standard.fbx", AN + "/UniversalAnimationLibrary2/UAL2_Standard.fbx")
W = ST + "/Weapons/Pistol_Umplix"
cp(PI + "/FBX/Pistol_Frame.fbx", W + "/Pistol_Frame.fbx"); cp(PI + "/FBX/Pistol_Magazine.fbx", W + "/Pistol_Magazine.fbx")
for i in ("1", "2"):
    for m in ("Albedo", "Normal", "Metalness", "Roughness", "AO"):
        cp(f"{PI}/Textures/Pistol_{i}/Pistol_{i}_{m}.png", f"{W}/Textures/Pistol_{i}/Pistol_{i}_{m}.png")
print("staged")
