# Zasoby zewnętrzne

Wszystkie zasoby poniżej pochodzą z bibliotek CC0 (Poly Haven i ambientCG), mają rozdzielczość 2K i zachowane oryginalne nazwy plików. Każdy nowy zasób dopisz do tabeli.

| Ścieżka | Nazwa | Źródło | Licencja | Pobrane mapy |
| --- | --- | --- | --- | --- |
| `Assets/_Project/Textures/Stone/large_sandstone_blocks_01/` | Large Sandstone Blocks 01 (mur główny: duże, zwietrzałe bloki) | https://polyhaven.com/a/large_sandstone_blocks_01 | CC0 | `diff`, `nor_gl`, `arm`, `disp` |
| `Assets/_Project/Textures/Stone/broken_wall/` | Broken Wall (mur z łamanego kamienia) | https://polyhaven.com/a/broken_wall | CC0 | `diff`, `nor_gl`, `arm`, `disp` |
| `Assets/_Project/Textures/Stone/Rock064/` | Rock 064 (omszały mur z układanych kamieni) | https://ambientcg.com/a/Rock064 | CC0 | `Color`, `NormalGL`, `Roughness`, `AmbientOcclusion`, `Displacement` |
| `Assets/_Project/Textures/Stone/Moss004/` | Moss 004 (sam mech, do mieszania na murach) | https://ambientcg.com/a/Moss004 | CC0 | `Color`, `NormalGL`, `Roughness`, `AmbientOcclusion`, `Displacement` |
| `Assets/_Project/Textures/Stone/rock_boulder_dry/` | Rock Boulder Dry (szara skała na głazy i gruz) | https://polyhaven.com/a/rock_boulder_dry | CC0 | `diff`, `nor_gl`, `arm`, `disp` |
| `Assets/_Project/Textures/Stone/rock_face_03/` | Rock Face 03 (spękana ściana skalna) | https://polyhaven.com/a/rock_face_03 | CC0 | `diff`, `nor_gl`, `arm`, `disp` |
| `Assets/_Project/Textures/Ground/cobblestone_floor_08/` | Cobblestone Floor 08 (stary, wytarty bruk) | https://polyhaven.com/a/cobblestone_floor_08 | CC0 | `diff`, `nor_gl`, `arm`, `disp` |
| `Assets/_Project/Textures/Ground/rocks_ground_02/` | Rocks Ground 02 (ubita ziemia z kamykami) | https://polyhaven.com/a/rocks_ground_02 | CC0 | `col`, `nor_gl`, `arm`, `height` |
| `Assets/_Project/Textures/Ground/forest_leaves_02/` | Forest Leaves 02 (ściółka z liśćmi i gałązkami) | https://polyhaven.com/a/forest_leaves_02 | CC0 | `diffuse`, `nor_gl`, `arm`, `disp` |
| `Assets/_Project/Textures/Ground/brown_mud_03/` | Brown Mud 03 (mokre błoto) | https://polyhaven.com/a/brown_mud_03 | CC0 | `diff`, `nor_gl`, `arm`, `disp` |
| `Assets/_Project/Textures/Foliage/LeafSet017/` | Leaf Set 017 (atlas: 6 liści bluszczu) | https://ambientcg.com/a/LeafSet017 | CC0 | `Color`, `Opacity`, `NormalGL`, `Roughness`, `Displacement` |
| `Assets/_Project/Textures/Foliage/Foliage001/` | Foliage 001 (atlas: pojedyncze źdźbła trawy) | https://ambientcg.com/a/Foliage001 | CC0 | `Color`, `Opacity`, `NormalGL`, `Roughness`, `Displacement` |
| `Assets/_Project/Textures/Foliage/fern_02/` | Fern 02 (atlas: liście paproci, tekstury modelu) | https://polyhaven.com/a/fern_02 | CC0 | `diff`, `alpha` (PNG), `nor_gl`, `arm` |
| `Assets/_Project/Models/dead_tree_trunk_02/` | Dead Tree Trunk 02 (model FBX: zwalony, martwy pień, LOD0–LOD3, najniższy LOD ma 10 390 trójkątów) | https://polyhaven.com/a/dead_tree_trunk_02 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Weapons/Pistol_Umplix/` | Pistol, autor Umplix / loafbrr (model FBX: pistolet samopowtarzalny w stylu 1911, 2243 trójkąty, skala rzeczywista ok. 24 cm; zamek, lufa, kurek, spust i magazynek to osobne siatki) | https://opengameart.org/content/pistol-5 | CC0 | `Pistol_Frame.fbx` (cały pistolet), `Pistol_Magazine.fbx` (sam magazynek); tekstury 1K w dwóch wariantach (`Pistol_1` jasna stal, `Pistol_2` ciemny, zużyty metal): `Albedo`, `Normal`, `Metalness`, `Roughness`, `AO` w podfolderze `Textures/` |
| `Assets/_Project/Models/Characters/Animations/UniversalAnimationLibrary/` | Universal Animation Library, wersja Standard, autor Quaternius (43 klipy na szkielecie humanoidalnym z 65 kośćmi, bez root motion, z manekinem: m.in. `Idle_Loop`, `Walk_Loop`, `Jog_Fwd_Loop`, `Sprint_Loop`, `Crouch_Idle_Loop`, `Crouch_Fwd_Loop`, `Punch_Jab`, `Punch_Cross`, `Hit_Chest`, `Hit_Head`, `Death01`, klipy `Pistol_*`) | https://quaternius.com/packs/universalanimationlibrary.html (pobrane z https://quaternius.itch.io/universal-animation-library) | CC0 | `UAL1_Standard.fbx` (plik z folderu `Unity` paczki) |
| `Assets/_Project/Models/Characters/Animations/UniversalAnimationLibrary2/` | Universal Animation Library 2, wersja Standard, autor Quaternius (43 klipy na tym samym szkielecie, bez root motion: m.in. `Zombie_Idle_Loop`, `Zombie_Walk_Fwd_Loop`, `Zombie_Scratch`, `Melee_Hook`, `Melee_Hook_Rec`, `Hit_Knockback`, `LayToIdle`, `Idle_Lantern_Loop`) | https://quaternius.com/packs/universalanimationlibrary2.html (pobrane z https://quaternius.itch.io/universal-animation-library-2) | CC0 | `UAL2_Standard.fbx` (plik z folderu `Unity` paczki) |

Oznaczenia map: w plikach z Poly Haven `arm` to AO w kanale R, szorstkość w G i metaliczność w B, a `nor_gl` to mapa normalnych w konwencji OpenGL. W plikach z ambientCG każda mapa jest osobnym plikiem, a `NormalGL` to również konwencja OpenGL.
