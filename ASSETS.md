# Wygląd Zagubionych i Łowców

Pliki w `Assets/_Project/Models/Characters/Resources/People/`

| Pliki | Źródło i prawa |
| --- | --- |
| `Lost0.jpg` … `Lost3.jpg`, `Hunter0.jpg` … `Hunter3.jpg` | Stroje 1K wygenerowane w OpenAI ImageGen na podstawie `T_Peasant_BaseColor.png` Quaterniusa (CC0, źródła poniżej). |
| `LostMale.jpg`, `LostFemale.jpg`, `HunterMale.jpg`, `HunterFemale.jpg` | Skóra 1K z ImageGen na atlasach `T_Superhero_Male_Ligh.png` i `T_Superhero_Female_Light_BaseColor.png` Quaterniusa (CC0). |
| `M_Lost*.mat`, `M_Hunter*.mat` | 12 własnych materiałów URP Lit na bazie materiałów postaci Quaterniusa z projektu, z powyższymi teksturami. |
| `Bindings.fbx`, `Sack.fbx`, `Wrap.fbx` | Własne modele opaski, worka i szala z Blendera 5.1. Wspólny materiał `Wool.mat` ze skanem tkaniny CC0 opisanym poniżej. |
| `Lost*.jpg`, `Hunter*.jpg` (wersja 2) | Własna korekta barw i kontrastu atlasów 1K powyżej. Zabrudzenia według UV modeli z użyciem skanów CC0 [Brown Mud 03](https://polyhaven.com/a/brown_mud_03) i `dirty_cloth_diff_1k.png` z posłania. |
| `Cowl.fbx`, `Wool.mat` | Własny kaptur z Blendera 5.1 i materiał URP Lit. Skan tkaniny CC0 z istniejącego posłania, `Models/Props/bedroll/textures/dirty_cloth_{diff,nor_gl}_1k.png`. |

# Wyznawcy

| Pliki | Źródło i prawa |
| --- | --- |
| `Textures/Cultists/Cultist0.jpg` … `Cultist3.jpg` | Własne: ciemnoczerwone szaty 1K przemalowane skryptem `Tools/cultists/make_robes.py` z `Hunter0.jpg` … `Hunter3.jpg` (wyżej; splot, fałdy i brud zostają jako jasność, kolor to cztery odcienie czerwieni z plamami barwnika i sadzy). |
| `Resources/Cultists/M_Cultist0.mat` … `M_Cultist3.mat`, `CultistTorch.prefab` | Własne, z menu `Tools/Labyrinth/Cultists/Build Cultist Assets`: kopie `M_Hunter*.mat` z czerwonymi mapami; pochodnia z materiałami `M_Prop_wet_wood` i `M_Prop_torch_head`. |
| `Models/Characters/Resources/Cultists/Cultist_Male.fbx`, `Cultist_Female.fbx` | Własne (claude22), skrypt Blendera 5.1 `Tools/blender/characters/cultist_robe.py`: szata do kostek z kapturem, szerokimi rękawami i sznurem, osobne siatki `Hood`, `Hood_Leader` (szpiczasty kaptur prowadzącego) i `Mantle_Leader` (jasna chusta), skórowane do szkieletu postaci Quaterniusa (CC0, wiersz `QuaterniusPeasant` niżej); z ciała Quaterniusa zostają głowa, dłonie i buty. |
| `Models/Characters/Cultists/Textures/T_CultistRobe0.jpg`, `T_CultistRobe1.jpg`, `T_CultistRobe_Normal.png`, `T_CultistMantle.jpg`, `T_CultistMantle_Normal.png` | Własne 1K złożone skryptem `Tools/blender/characters/cultist_textures.py` ze skanów CC0: [Poly Haven, Caban](https://polyhaven.com/a/caban) (wełna szaty), [Poly Haven, Rough Linen](https://polyhaven.com/a/rough_linen) (chusta i sznur), [Poly Haven, Brown Mud 03](https://polyhaven.com/a/brown_mud_03) (błoto przy rąbku, przetarcia). |
| `Resources/Cultists/M_CultistRobe0.mat`, `M_CultistRobe1.mat`, `M_CultistMantle.mat` | Własne (muse1), z menu `Tools/Labyrinth/Cultists/Build Robed Bodies`: materiał wełny z mapami szat wyżej. |
| `Models/Props/hand_torch/hand_torch.fbx` | Własny model z Blendera 5.1 (`Tools/blender/props/hand_torch.py`): drzewce i owinięta głowica pochodni ściennej (`torch.py`) bez żelaznego uchwytu, na tej samej teksturze skanu `wet_wood` (CC0). |

# Zapasy w labiryncie

Pliki w `Assets/_Project/Resources/Supplies/`

| Plik | Zastosowanie | Źródło i prawa |
| --- | --- | --- |
| `Ammo.fbx` | Wytłaczana puszka z klamrą i zawiasami, 3104 trójkąty | Własny model z Blendera 5.1, `Tools/blender/props/supplies.py` |
| `Bandage.fbx` | Zwój gazy z wiązaniem i luźną końcówką, 4088 trójkątów | Własny model z Blendera 5.1, ten sam skrypt |
| `Battery.fbx` | Ogniwo z wytartą etykietą i mosiężnymi obręczami, 1536 trójkątów | Własny model z Blendera 5.1, ten sam skrypt |
| `FieldSupplies.png` | Atlas koloru gazy, etykiety, blachy i mosiądzu | Własna grafika wygenerowana w OpenAI ImageGen |
| `rough_linen_nor_gl_1k.jpg` | Splot bandaża | [Poly Haven, Rough Linen](https://polyhaven.com/a/rough_linen), CC0 |
| `rusty_metal_02_nor_gl_1k.jpg` | Wżery puszki i ogniwa | [Poly Haven, Rusty Metal 02](https://polyhaven.com/a/rusty_metal_02), CC0 |
| `AmmoSurface.mat`, `BandageSurface.mat`, `BatterySurface.mat` | Materiały URP Lit z powyższych tekstur | Własne, utworzone w Unity |

# Ilustracje menu

| Ścieżka | Motyw | Źródło i prawa |
| --- | --- | --- |
| `Assets/_Project/Resources/UI/Beacon.png` | Pauza, wędrowiec i Latarnia | Własna ilustracja wygenerowana dla gry w OpenAI ImageGen, bez zewnętrznych materiałów |
| `Assets/_Project/Resources/UI/Embers.png` | Koniec próby, gasnąca lampa | Własna ilustracja wygenerowana w OpenAI ImageGen na podstawie Beacon.png, bez zewnętrznych materiałów |
| `Assets/_Project/Resources/UI/LastPage.png` | Kartka poprzednika ze szkicem Latarni i labiryntu | Własna ilustracja wygenerowana w OpenAI ImageGen dla gry, bez materiałów zewnętrznych |

# Kartki dziennika

| Ścieżka | Motyw | Źródło i prawa |
| --- | --- | --- |
| `Assets/_Project/Resources/Notes/leaf-01.jpg` … `leaf-30.jpg` | Zapisane kartki z `catalog.json` (883 × 585 px): tekst kartki po polsku pismem odręcznym albo maszynowym, zależnie od autora, z drobnymi rysunkami na marginesach | Własne grafiki wygenerowane dla gry w OpenAI ImageGen przez astra1, bez zewnętrznych materiałów |

# Modele dziedzińca

- `Assets/_Project/Models/Props/Generated/stone_well/` — własny projekt cembrowiny w OpenAI ImageGen, geometria z lokalnego TRELLIS.2, retopologia `well_ring.py` i Blender 5.1. Mapy PBR 1K [Mossy Rock](https://polyhaven.com/a/mossy_rock) z Poly Haven, CC0.

- `Assets/_Project/Models/Props/Generated/veiled_statue/` — posąg z cokołem. Skany CC0 [Gothic Statue](https://polyhaven.com/a/gothic_statue) i [Rock Pitted Mossy](https://polyhaven.com/a/rock_pitted_mossy) z Poly Haven. Redukcja, model cokołu i atlas PBR 1K w Blenderze 5.1 (`Tools/blender/props/courtyard.py`).

- `Assets/_Project/Models/Props/Generated/ono_figure/` — postać Onego v2 (`ono_figure.fbx`, LOD0/1/2: 19 968 / 6 000 / 1 600 tr., 2,6 m; mapy `ono_figure_diff/nor_gl/arm_1k.png`). Kształt wygenerowany lokalnie TRELLIS.2 z własnego obrazu `Tools/trellis/inputs/ono.png` (patrz „Obrazy wejściowe pakietu N”); surowa siatka nie jest w repozytorium. Oczyszczenie, wygładzenie schodków, przebudowa kaptura, ramion i fałd, siatki, UV i wypalenie tekstur (proceduralna wełna, zacieki, błoto) w Blenderze 5.1 skryptem `Tools/blender/creatures/ono_figure.py`, bez skanów z zewnątrz. Własne, CC0.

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
| `Assets/_Project/Textures/Ground/mud_forest/` | Mud Forest (leśne błoto; zalane dno i skarpy Mglistych Mokradeł) | https://polyhaven.com/a/mud_forest | CC0 | `diff`, `nor_gl`, `arm`, `disp` (2K) |
| `Assets/_Project/Textures/Ground/brown_mud_rocks_01/` | Brown Mud Rocks 01 (błoto z kamieniami; pas kamieni przy linii wody) | https://polyhaven.com/a/brown_mud_rocks_01 | CC0 | `diff`, `nor_gl`, `arm`, `disp` (2K) |
| `Assets/_Project/Textures/Ground/dry_decay_leaves/` | Dry Decay Leaves (gruby dywan suchych liści; warstwa liści gruntu Martwego Lasu) | https://polyhaven.com/a/dry_decay_leaves | CC0 | `diff`, `nor_gl`, `arm`, `disp` (2K) |
| `Assets/_Project/Textures/Ground/forest_leaves_04/` | Forest Leaves 04 (ściółka z liśćmi i ziemią; warstwa ziemi gruntu Martwego Lasu) | https://polyhaven.com/a/forest_leaves_04 | CC0 | `diff`, `nor_gl`, `arm`, `disp` (2K) |
| `Assets/_Project/Textures/World/T_mud_forest_Mask.png`, `T_brown_mud_rocks_01_Mask.png`, `Assets/_Project/Materials/World/M_LabyrinthGround_Wet.mat` | Maski dwóch skanów błota z wierszy wyżej i materiał mokrego podłoża krain z wodą, zrobione skryptem `Tools/Labyrinth/Build World Materials` | jak wyżej | CC0 | PNG 1K |
| `Assets/_Project/Textures/Water/T_Water_RipplesA_Normal.png` | 3dtextures.me, Water 001 (mapa normalnych zmarszczek wody) | https://3dtextures.me/2017/12/28/water-001/ | CC0 | `NORM`, zmniejszona do 1024 px |
| `Assets/_Project/Textures/Water/T_Water_RipplesB_Normal.png` | 3dtextures.me, Water 002 (druga, drobniejsza warstwa zmarszczek) | https://3dtextures.me/2018/11/29/water-002/ | CC0 | `NORM`, zmniejszona do 1024 px |
| `Assets/_Project/Textures/Water/T_Water_RainRings.png` | OpenGameArt: Seamless animated raindrop ripples texture (30 klatek wysokości kręgów od kropli) | https://opengameart.org/content/seamless-animated-raindrop-ripples-texture | CC0 | klatki zamienione na normalne (RG) i wysokość (B), atlas 8 x 4 po 256 px |
| `Assets/_Project/Textures/Water/T_Water_Duckweed.png` | Wikimedia Commons: Lemna minor NRCS-1 (zdjęcie rzęsy wodnej, USDA NRCS) | https://commons.wikimedia.org/wiki/File:Lemna_minor_NRCS-1.jpg | domena publiczna (praca rządu USA) | kwadratowy wycinek zrobiony powtarzalnym, alfa = pokrycie zielenią, 1024 px |
| `Assets/_Project/Textures/Water/T_Water_Leaves.png` | Scattered Leaves 006 (rozsypane liście; liście na wodzie) | https://ambientcg.com/a/ScatteredLeaves006 | CC0 | `Color` + `Opacity` w alfie, 1024 px |
| `Assets/_Project/Textures/World/`, `Assets/_Project/Materials/World/`, `Assets/_Project/Resources/World/MazeVisualSettings.asset` | Pochodne skanów kamienia i podłoża z wierszy wyżej, zrobione skryptem `Tools/Labyrinth/Build World Materials`: 7 spakowanych masek `T_<nazwa>_Mask.png` (okluzja w R przeskalowana tak, by płaskie miejsca były białe, chropowatość w G, wysokość w B rozciągnięta do pełnego zakresu), wygenerowana przez nas powtarzalna tekstura szumu `T_World_Noise.png` (cztery częstotliwości w kanałach RGBA), materiały muru i podłoża oraz ustawienia wyglądu labiryntu | jak wyżej; tekstura szumu jest nasza | CC0 | PNG 1K i 512 px |
| `Assets/_Project/Textures/Foliage/LeafSet017/` | Leaf Set 017 (atlas: 6 liści bluszczu) | https://ambientcg.com/a/LeafSet017 | CC0 | `Color`, `Opacity`, `NormalGL`, `Roughness`, `Displacement` |
| `Assets/_Project/Textures/Foliage/Foliage001/` | Foliage 001 (atlas: pojedyncze źdźbła trawy) | https://ambientcg.com/a/Foliage001 | CC0 | `Color`, `Opacity`, `NormalGL`, `Roughness`, `Displacement` |
| `Assets/_Project/Textures/Foliage/Foliage006/` | Foliage 006 (atlas: długie proste źdźbła; trzciny Mglistych Mokradeł) | https://ambientcg.com/a/Foliage006 | CC0 | `Color`, `Opacity`, `NormalGL` (2K) |
| `Assets/_Project/Textures/Foliage/fern_02/` | Fern 02 (atlas: liście paproci, tekstury modelu) | https://polyhaven.com/a/fern_02 | CC0 | `diff`, `alpha` (PNG), `nor_gl`, `arm` |
| `Assets/_Project/Models/dead_tree_trunk_02/` | Dead Tree Trunk 02 (model FBX: zwalony, martwy pień, LOD0–LOD3, najniższy LOD ma 10 390 trójkątów) | https://polyhaven.com/a/dead_tree_trunk_02 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Weapons/Pistol_Umplix/` | Pistol, autor Umplix / loafbrr (model FBX: pistolet samopowtarzalny w stylu 1911, 2243 trójkąty, skala rzeczywista ok. 24 cm; zamek, lufa, kurek, spust i magazynek to osobne siatki) | https://opengameart.org/content/pistol-5 | CC0 | `Pistol_Frame.fbx` (cały pistolet), `Pistol_Magazine.fbx` (sam magazynek); tekstury 1K w dwóch wariantach (`Pistol_1` jasna stal, `Pistol_2` ciemny, zużyty metal): `Albedo`, `Normal`, `Metalness`, `Roughness`, `AO` w podfolderze `Textures/` |
| `Assets/_Project/Textures/Weapons/Pistol_MetallicSmoothness.png`, `Assets/_Project/Materials/Weapons/Pistol.mat`, `Assets/_Project/Resources/Weapons/PistolViewModel.prefab` | Pochodne pistoletu Umplix z wiersza wyżej, zrobione skryptem `Tools/Labyrinth/Weapons/Build Pistol Assets`: mapa metaliczności i gładkości dla URP (`Pistol_2_Metalness` w kanałach RGB, odwrócona `Pistol_2_Roughness` w alfie), materiał URP Lit i prefab modelu w dłoni | https://opengameart.org/content/pistol-5 | CC0 | PNG 1K |
| `Assets/_Project/Models/Characters/Animations/UniversalAnimationLibrary/` | Universal Animation Library, wersja Standard, autor Quaternius (43 klipy na szkielecie humanoidalnym z 65 kośćmi, bez root motion, z manekinem: m.in. `Idle_Loop`, `Walk_Loop`, `Jog_Fwd_Loop`, `Sprint_Loop`, `Crouch_Idle_Loop`, `Crouch_Fwd_Loop`, `Punch_Jab`, `Punch_Cross`, `Hit_Chest`, `Hit_Head`, `Death01`, klipy `Pistol_*`) | https://quaternius.com/packs/universalanimationlibrary.html (pobrane z https://quaternius.itch.io/universal-animation-library) | CC0 | `UAL1_Standard.fbx` (plik z folderu `Unity` paczki) |
| `Assets/_Project/Models/Characters/Animations/UniversalAnimationLibrary2/` | Universal Animation Library 2, wersja Standard, autor Quaternius (43 klipy na tym samym szkielecie, bez root motion: m.in. `Zombie_Idle_Loop`, `Zombie_Walk_Fwd_Loop`, `Zombie_Scratch`, `Melee_Hook`, `Melee_Hook_Rec`, `Hit_Knockback`, `LayToIdle`, `Idle_Lantern_Loop`) | https://quaternius.com/packs/universalanimationlibrary2.html (pobrane z https://quaternius.itch.io/universal-animation-library-2) | CC0 | `UAL2_Standard.fbx` (plik z folderu `Unity` paczki) |
| `Assets/_Project/Models/Characters/QuaterniusPeasant/` | Peasant Male i Peasant Female, części autorstwa Quaterniusa (postać złożona przez nas w Blenderze z dwóch paczek: strój Peasant z Modular Character Outfits – Fantasy oraz głowa, szyja, przedramiona i dłonie z Universal Base Characters, dopasowane do szkieletu stroju; 65 kości, T-poza, wzrost ok. 1,8 m i 1,75 m; fryzury i broda to osobne siatki do włączania) | https://quaternius.com/packs/modularcharacteroutfitsfantasy.html i https://quaternius.com/packs/universalbasecharacters.html (pobrane z https://quaternius.itch.io/modular-character-outfits-fantasy i https://quaternius.itch.io/universal-base-characters, wersje Standard) | CC0 | `Peasant_Male.fbx` (17 154 trójkąty, z czterema fryzurami 23 225), `Peasant_Female.fbx` (22 076 trójkątów, z trzema fryzurami 29 096); w podfolderze `Textures/`: strój `T_Peasant_*` pomniejszony z 4K do 2K (trzy warianty `BaseColor`, `Normal`, `ORM`), skóra `T_Superhero_Male_*` i `T_Superhero_Female_*` (jasna i ciemna, `Normal`, `Roughness`), oczy `T_Eye_*`, włosy `T_Hair_1_*` i `T_Hair_2_*`; mapy normalnych w konwencji OpenGL |
| `Assets/_Project/Textures/Enemies/`, `Assets/_Project/Materials/Enemies/`, `Assets/_Project/Animations/Enemies/EnemyHuman.controller`, `Assets/_Project/Resources/Enemies/EnemyConfig.asset` | Pochodne postaci Quaterniusa i bibliotek animacji z wierszy wyżej, zrobione skryptem `Tools/Labyrinth/Enemies/Build Enemy Assets`: maska URP stroju `T_Peasant_MetallicOcclusionSmoothness.png` (z `T_Peasant_ORM`: metaliczność w R, okluzja w G, odwrócona chropowatość w alfie, pomniejszona do 1K), wygenerowana przez nas powtarzalna plamista tekstura brudu `T_Grime_Detail.png`, 10 materiałów URP Lit (3 stroje, 4 skóry, 2 włosy, oczy), kontroler animacji i konfiguracja przeciwnika | jak wyżej; tekstura brudu jest nasza | CC0 | PNG 1K i 256 px |
| `Assets/_Project/Models/Props/boulder_01/` | Boulder 01 (model FBX: głaz ok. 1,3 x 1,8 x 1,0 m, 11 994 trójkąty, zredukowany w Blenderze ze 123 976 z zachowaniem UV; tekstury 2K) | https://polyhaven.com/a/boulder_01 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/namaqualand_boulder_02/` | Namaqualand Boulder 02 (model FBX: duży głaz ok. 2,5 x 1,2 x 0,9 m, 11 999 trójkątów, zredukowany ze 97 964; tekstury 2K) | https://polyhaven.com/a/namaqualand_boulder_02 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/namaqualand_boulder_05/` | Namaqualand Boulder 05 (model FBX: głaz ok. 1,4 x 0,7 x 0,5 m, 12 000 trójkątów, zredukowany z 89 618; tekstury 2K) | https://polyhaven.com/a/namaqualand_boulder_05 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/namaqualand_boulder_06/` | Namaqualand Boulder 06 (model FBX: głaz ok. 0,7 x 1,2 x 0,65 m, 12 000 trójkątów, zredukowany ze 109 114; tekstury 2K) | https://polyhaven.com/a/namaqualand_boulder_06 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/rock_07/` | Rock 07 (model FBX: kamień wielkości głowy, ok. 0,17 x 0,32 x 0,14 m, 9996 trójkątów, zredukowany z 27 830; tekstury 1K) | https://polyhaven.com/a/rock_07 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/stone_01/` | Stone 01 (model FBX: mały kamień ok. 15 x 9 x 7 cm, 5996 trójkątów, zredukowany z 71 916; tekstury 1K) | https://polyhaven.com/a/stone_01 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/namaqualand_stones_01/` | Namaqualand Stones 01 (model FBX: zestaw kilku luźnych kamieni i odłamków ok. 1,0 x 0,1 x 0,08 m, 13 994 trójkąty, zredukowany ze 70 124; tekstury 2K) | https://polyhaven.com/a/namaqualand_stones_01 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/stone_fire_pit/` | Stone Fire Pit (model FBX: palenisko z pierścienia kamieni, ok. 1,45 x 1,43 x 0,39 m, 3887 trójkątów; tekstury 2K) | https://polyhaven.com/a/stone_fire_pit | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/wooden_crate_01/` | Wooden Crate 01 (model FBX: drewniana skrzynia ok. 0,83 x 0,41 x 0,35 m, 6576 trójkątów; tekstury 2K) | https://polyhaven.com/a/wooden_crate_01 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/wooden_crate_02/` | Wooden Crate 02 (model FBX: duża drewniana skrzynia ok. 1,17 x 0,53 x 0,46 m, 5176 trójkątów; tekstury 2K) | https://polyhaven.com/a/wooden_crate_02 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/wooden_bucket_01/` | Wooden Bucket 01 (model FBX: drewniane wiadro ok. 0,37 x 0,34 x 0,55 m z uchwytem, 5116 trójkątów; tekstury 1K) | https://polyhaven.com/a/wooden_bucket_01 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/vintage_oil_lamp/` | Vintage Oil Lamp (model FBX: lampa naftowa ok. 22 x 22 x 80 cm, 7208 trójkątów, osobne materiały szkła i płomienia; tekstury 1K) | https://polyhaven.com/a/vintage_oil_lamp | CC0 | `diff`, `nor_gl`, `arm` oraz PNG szkła i płomienia w podfolderze `textures/` |
| `Assets/_Project/Models/Props/root_cluster_01/` | Root Cluster 01 (model FBX: kopiec ziemi z korzeniami ok. 4,1 x 2,7 x 1,5 m; zredukowany w Blenderze 5.1 z 225 261 do 16 000 / 3500 trójkątów z zachowaniem UV, `Tools/blender/props/decimate_scan.py`; tekstury 1K) | https://polyhaven.com/a/root_cluster_01 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/wall_roots/textures/bark_willow_02_*_1k.jpg` | Bark Willow 02 (tekstura kory: `diff`, `nor_gl`, `arm`, 1K) — kora korzeni rozsadzających mury | https://polyhaven.com/a/bark_willow_02 | CC0 | |
| `Assets/_Project/Models/Props/wall_roots/roots_*.fbx` | Korzenie rozsadzające mury Martwego Lasu (5 modeli: wyłom z wypchniętymi blokami, ciemna szczelina, korzenie po murze i pod uniesionym brukiem, LOD0–2) | wykonane skryptem Blendera `Tools/blender/props/wall_roots.py` na skanie Bark Willow 02 i kamieniu murów | CC0 (nasze) | |
| `Assets/_Project/Models/Props/dead_tree_trunk/` | Dead Tree Trunk (model FBX: cienka martwa kłoda ok. 3,05 x 0,29 x 0,28 m; zredukowana ze 101 802 do 7000 / 1500 trójkątów, `decimate_scan.py`; tekstury 1K) | https://polyhaven.com/a/dead_tree_trunk | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/wooden_lantern_01/` | Wooden Lantern 01 (model FBX: latarnia w drewnianej oprawie ok. 22 x 23 x 53 cm, 8321 trójkątów, osobny materiał szkła; tekstury 1K) | https://polyhaven.com/a/wooden_lantern_01 | CC0 | `diff`, `nor_gl`, `arm` oraz PNG szkła w podfolderze `textures/` |
| `Assets/_Project/Models/Props/dead_quiver_trunk/` | Dead Quiver Trunk (model FBX: stojące, martwe, nagie drzewo ok. 0,3 x 0,27 x 2,0 m, 17 978 trójkątów; tekstury 2K) | https://polyhaven.com/a/dead_quiver_trunk | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/tree_stump_01/` | Tree Stump 01 (model FBX: pień ściętego drzewa ok. 1,4 x 1,6 x 0,57 m, 34 999 trójkątów, zredukowany z 41 046; tekstury 2K) | https://polyhaven.com/a/tree_stump_01 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/tree_stump_02/` | Tree Stump 02 (model FBX: pień ściętego drzewa ok. 1,5 x 1,4 x 0,52 m, 38 000 trójkątów, zredukowany z 62 345; tekstury 2K) | https://polyhaven.com/a/tree_stump_02 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/dry_branches_medium_01/` | Dry Branches Medium 01 (model FBX: kupa suchych gałęzi ok. 1,06 x 1,3 x 0,34 m, 16 803 trójkąty; tekstury 2K) | https://polyhaven.com/a/dry_branches_medium_01 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/wooden_ladder/` | Wooden Ladder (model FBX: stara drewniana drabina ok. 0,96 x 0,5 x 1,33 m, 8492 trójkąty; tekstury 2K) | https://polyhaven.com/a/wooden_ladder | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/iron_gibbet_cage/` | Żelazna klatka szubieniczna z nitowanych prętów i obręczy, z kółkiem u góry: `iron_gibbet_cage.fbx` wisząca, 0,63 x 0,63 x 1,79 m, 5083 trójkąty; `iron_gibbet_cage_fallen.fbx` leżąca na boku, wgnieciona i wygięta, 1,72 x 0,64 x 0,60 m, 5083 trójkąty; tekstury 1K | własny model, wygenerowany skryptem Blendera (`Tools/blender/props/`) | CC0 | `rusty_iron_diff`, `_nor_gl`, `_arm` w podfolderze `textures/`; ten zestaw rdzawego żelaza dzielą też kosz ogniowy, łańcuch i uchwyt pochodni |
| `Assets/_Project/Models/Props/wall_slot/wall_slot.fbx` | Szczelina handlarza w murze (pakiet X): obramienie z ciosów (węgary, parapet, wsporniki, nadproże, daszek) wokół otworu 0,46 x 0,26 m na wysokości 1,15 m, głębokość 0,30 m; obiekty `Frame` i `Void` | własny model, wygenerowany skryptem Blendera (`Tools/blender/props/wall_slot.py`, Claude) | CC0 | bez własnych tekstur: rama w `M_Prop_TraderSlot` (kopia skanu gruzu `M_Prop_Rubble`, tint 0,62, więcej mchu), wnętrze w `M_Prop_Charred` (skan spalenizny); prefab `Resources/Trade/TraderSlot.prefab` z menu `Tools/Labyrinth/Trade/Build Trader Slot` |
| `Assets/_Project/Models/Props/captive_cage/captive_cage.fbx` | Klatka Łowców na jeńca (pakiet AK): skrzynia z kwadratowych prętów 1,7 x 1,6 x 2,0 m na pomoście z mokrych desek, drzwi z prętów z zawiasem, skobel i kłódka jako osobne obiekty (`captive_cage`, `captive_door`, `captive_lock`), razem 5944 trójkąty | własny model, wygenerowany skryptem Blendera (`Tools/blender/props/cage.py -- captive`, claude8) | CC0 | bez własnych tekstur: materiały `M_Prop_rusty_iron` i `M_Prop_wet_wood` (skany z `iron_gibbet_cage/textures/` i `wall_torch/textures/`); `Resources/Captives/CaptiveResources.asset` i `Animations/Captives/Captive.controller` (klipy Universal Animation Library) składa menu `Tools/Labyrinth/Captives/Build Captive Assets` |
| `Assets/_Project/Models/Props/iron_brazier/` | Żelazny kosz ogniowy na trzech nogach, otwarty od góry, ze zwiniętymi końcami prętów, 0,77 x 0,80 x 0,97 m, 4362 trójkąty | własny model, wygenerowany skryptem Blendera (`Tools/blender/props/`) | CC0 | zestaw `rusty_iron` z `iron_gibbet_cage/textures/` |
| `Assets/_Project/Models/Props/wall_torch/` | Pochodnia w kutym uchwycie ściennym: drewniany trzonek, głowica z wypchanego rdzenia owiniętego trzema warstwami podartych pasów sukna z luźnymi końcami, ok. 0,6 m wzdłuż trzonka, 0,12 x 0,31 x 0,55 m, 3593 trójkąty; punkt zaczepienia na tylnej ściance płytki, pochodnia wychyla się w stronę +Z modelu | własny model, wygenerowany skryptem Blendera (`Tools/blender/props/`) | CC0 | trzy materiały: `rusty_iron` (z `iron_gibbet_cage/textures/`), `wet_wood` (trzonek, lewa połowa tekstury `wet_wood_diff`, `_nor_gl`, `_arm` z podfolderu `textures/`) i `torch_head` (głowica, prawa połowa tej samej tekstury; w Unity osmolona i żarząca się, gdy pochodnia płonie) |
| `Assets/_Project/Models/Props/iron_chain/` | Kuty łańcuch: `iron_chain_1m.fbx` prosty odcinek 1 m z 14 ogniw, 0,05 x 0,05 x 1,03 m, 1680 trójkątów, punkt zaczepienia na górze, kolejny odcinek stawia się dokładnie 1 m niżej; `iron_chain_manacle.fbx` krótki odcinek z kajdanami na zawiasie, 0,13 x 0,05 x 0,52 m, 1182 trójkąty | własny model, wygenerowany skryptem Blendera (`Tools/blender/props/`) | CC0 | zestaw `rusty_iron` z `iron_gibbet_cage/textures/` |
| `Assets/_Project/Models/Props/bedroll/` | Posłanie z wełnianego koca: `bedroll_rolled.fbx` zwinięte i spięte dwoma rzemieniami, 0,73 x 0,21 x 0,19 m, 1496 trójkątów; `bedroll_flat.fbx` rozłożone i pomięte na ziemi, 1,91 x 0,75 x 0,11 m, 2456 trójkątów; tekstury 1K | własny model, wygenerowany skryptem Blendera (`Tools/blender/props/`) | CC0 | `dirty_cloth_diff`, `_nor_gl`, `_arm` w podfolderze `textures/` (u < 0,85: wełna, reszta: skóra rzemieni) |
| `Assets/_Project/Models/Props/bones/` | Kości: `bone_femur.fbx` kość udowa 0,45 x 0,11 x 0,07 m, 1200 trójkątów; `bone_rib.fbx` żebro 0,18 x 0,15 x 0,05 m, 252 trójkąty; `bones_pile.fbx` kupka 8 kości w jednej siatce, 0,39 x 0,47 x 0,12 m, 1330 trójkątów; tekstury 1K | własny model, wygenerowany skryptem Blendera (`Tools/blender/props/`) | CC0 | `bone_diff`, `_nor_gl`, `_arm` w podfolderze `textures/`, wspólne z czaszką |
| `Assets/_Project/Models/Props/rubble/rubble_pieces.fbx` | Kawałki zwalonego muru: ciosy `ashlar`, `cube`, `slab`, blok pęknięty na dwoje `split`, blok z odłamanym końcem `broken`, bęben kolumny `drum` i dwa odpryski `chip_a`, `chip_b`; fazowane krawędzie, wyszczerbione naroża, przełam z przemieszczonej powierzchni (boolean EXACT), w kolorach wierzchołków zapieczone zacienienie i wypukłość; po dwa poziomy szczegółów (LOD0 160-2000, LOD1 60-400 trójkątów), 0,26-1,19 m | własny model, wygenerowany skryptem Blendera (`Tools/blender/props/rubble.py`) | CC0 | bez UV i własnych tekstur: w Unity materiał `M_Prop_Rubble` rzutuje ze świata skan murów Rock064 (ambientCG, CC0) i mech Moss004 |
| `Assets/_Project/Models/Props/wine_barrel_01/` | Wine Barrel 01 (model FBX: dębowa beczka z żelaznymi obręczami, 0,74 x 0,76 x 0,87 m, 10820 trójkątów; tekstury 1K) | https://polyhaven.com/a/wine_barrel_01 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/brass_pot_02/` | Brass Pot 02 (model FBX: niski metalowy garnek z rączką, 0,37 x 0,30 x 0,11 m, 3344 trójkąty; tekstury 1K; w obozie garnek przy ognisku) | https://polyhaven.com/a/brass_pot_02 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/wooden_axe_02/` | Wooden Axe 02 (model FBX: siekiera, 0,05 x 0,23 x 0,70 m, 2218 trójkątów; tekstury 1K; w obozie oparta o mur) | https://polyhaven.com/a/wooden_axe_02 | CC0 | `diff`, `nor_gl`, `arm` w podfolderze `textures/` |
| `Assets/_Project/Models/Props/skull/` | Czaszka ludzka bez żuchwy, twarzą w stronę +Z modelu, 0,15 x 0,21 x 0,17 m, 3800 trójkątów | własny model, wygenerowany skryptem Blendera (`Tools/blender/props/`) | CC0 | zestaw `bone` z `bones/textures/` |
| `Assets/_Project/Audio/Footsteps/footstep_stone_01-05, footstep_grass_01-05` | Kenney, Impact Sounds: kroki na betonie i trawie (pliki `footstep_concrete_000-004`, `footstep_grass_000-004`) | https://kenney.nl/assets/impact-sounds | CC0 (License.txt w paczce) | OGG |
| `Assets/_Project/Audio/Impacts/bullet_stone_02-03; Human/body_fall_02-03, melee_punch_01-05` | Kenney, Impact Sounds: `impactMining_000-001` (trafienie w kamień), `impactSoft_heavy_000-001` (upadek ciała), `impactPunch_heavy_000-002` i `impactPunch_medium_000-001` (uderzenia) | https://kenney.nl/assets/impact-sounds | CC0 (License.txt w paczce) | OGG |
| `Assets/_Project/Audio/Footsteps/footstep_stone_06-11` | Fantozzi's Footsteps (Grass/Sand & Stone): kroki na kamieniu L/R 1-3 | https://opengameart.org/content/fantozzis-footsteps-grasssand-stone | CC0 | OGG |
| `Assets/_Project/Audio/Footsteps/footstep_stone_12, footstep_leaves_01-02, footstep_gravel_01, footstep_mud_06` | Different steps on wood, stone, leaves, gravel and mud (`stone01`, `leaves01-02`, `gravel`, `mud02`) | https://opengameart.org/content/different-steps-on-wood-stone-leaves-gravel-and-mud | CC0 | OGG |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_01-02` | Gunshots (`22 Magnum`, `22 Pistol`) | https://opengameart.org/content/gunshots | CC0 | WAV 96 kHz |
| `Assets/_Project/Audio/Weapons/pistol_reload_full_02` | Gun reload sounds (`gunreload1`) | https://opengameart.org/content/gun-reload-sounds | CC0 | WAV |
| `Assets/_Project/Audio/Weapons/pistol_reload_full_03` | Handgun Reload Sound Effect (`reload`) | https://opengameart.org/content/handgun-reload-sound-effect | CC0 | WAV |
| `Assets/_Project/Audio/Creatures/crow_caw_05` | Crow (`crow_0`) | https://opengameart.org/content/crow | CC0 | OGG |
| `Assets/_Project/Audio/Creatures/crow_caw_06` | Crow caw | https://opengameart.org/content/crow-caw | CC0 | WAV |
| `Assets/_Project/Audio/Creatures/crow_flock_02` | Crows singing | https://opengameart.org/content/crows-singing | CC0 | OGG |
| `Assets/_Project/Audio/Ambience/wind_whoosh_loop_01` | wind whoosh loop | https://opengameart.org/content/wind-whoosh-loop | CC0 | OGG |
| `Assets/_Project/Audio/Ambience/fire_crackle_loop_03` | Fire Crackling (`fire-1`) | https://opengameart.org/content/fire-crackling | CC0 | OGG |
| `Assets/_Project/Audio/Ambience/rain_loop_02` | Rain (loopable), plik `1.ogg` | https://opengameart.org/content/rain-loopable | CC0 | OGG |
| `Assets/_Project/Audio/Ambience/thunder_rain_02` | Rain + Long Thunder | https://opengameart.org/content/rain-long-thunder | CC0 | OGG |
| `Assets/_Project/Audio/Human/breathing_tired_01` | Breathing Tired | https://opengameart.org/content/breathing-tired | CC0 | WAV |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_03` | Freesound: Glock 19X | https://freesound.org/s/828786/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_04` | Freesound: 9mm _Gunshot.mp3 | https://freesound.org/s/687398/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_05` | Freesound: 9mm.mp3 | https://freesound.org/s/233318/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Weapons/pistol_dry_fire_01` | Freesound: 9mm Handgun Being Dry Fired | https://freesound.org/s/674568/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Weapons/pistol_dry_fire_02` | Freesound: snub_nose_357_magnum_noisegate | https://freesound.org/s/645316/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Weapons/pistol_dry_fire_03` | Freesound: handgun-dryfire.wav | https://freesound.org/s/119168/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Weapons/pistol_mag_out_01` | Freesound: Magazine Removal | https://freesound.org/s/171208/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Weapons/pistol_mag_out_02` | Freesound: Airsoft 1911 Mag Release | https://freesound.org/s/880840/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Weapons/pistol_mag_in_01` | Freesound: Magazine Insert | https://freesound.org/s/171209/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Weapons/pistol_mag_in_02` | Freesound: Airsoft 1911 Mag Insert | https://freesound.org/s/880839/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Weapons/pistol_mag_change_01` | Freesound: Handgun clip change | https://freesound.org/s/812532/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Weapons/pistol_slide_rack_01` | Freesound: Sig Sauer P229 Handgun slide rack | https://freesound.org/s/442560/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Weapons/pistol_reload_full_01` | Freesound: A generic 9mm pistol being reloaded once | https://freesound.org/s/854499/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Impacts/bullet_ground_01` | Freesound: Bullet impact ground (subsonic) SFX | https://freesound.org/s/789388/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Impacts/ricochet_01` | Freesound: bullet ricochet.wav | https://freesound.org/s/30932/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Impacts/ricochet_02` | Freesound: Ricochet 4.wav | https://freesound.org/s/394187/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Impacts/ricochet_03` | Freesound: pistol_riccochet.ogg | https://freesound.org/s/213925/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Footsteps/footstep_mud_01-05` | Freesound: Mud Footsteps (pocięte ffmpeg-iem na 5 pojedynczych kroków) | https://freesound.org/s/840086/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Ambience/wind_calm_loop_01` | Freesound: loop smooth muffled rushing air tone ... distant wind trees forest | https://freesound.org/s/454072/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Ambience/wind_gusty_loop_01` | Freesound: Gusty Wind | https://freesound.org/s/817189/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Ambience/wind_strong_loop_01` | Freesound: Ambiance_Wind_Strong_Warehouse_Loop | https://freesound.org/s/591664/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Creatures/crow_caw_01` | Freesound: Unusual Crow Caw Call 1 | https://freesound.org/s/855095/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Creatures/crow_caw_02` | Freesound: Unusual Crow Caw Call 2 | https://freesound.org/s/855096/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Creatures/crow_caw_03` | Freesound: Crow Caw (qubodup) | https://freesound.org/s/813115/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Creatures/crow_caw_04` | Freesound: Crow Caw (Jofae) | https://freesound.org/s/361470/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Creatures/crow_flock_01` | Freesound: A Murder of Crows | https://freesound.org/s/214869/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Ambience/fire_crackle_loop_01` | Freesound: Crackling Flames (loop) | https://freesound.org/s/813328/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Ambience/fire_crackle_loop_02` | Freesound: Fireplace | https://freesound.org/s/852107/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Ambience/water_drip_stone_loop_01` | Freesound: Water Dripping (Large Echo) | https://freesound.org/s/162116/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Ambience/rain_loop_01` | Freesound: Slowly Raining Loop | https://freesound.org/s/177479/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Ambience/thunder_distant_01` | Freesound: Rain distant thunder.wav | https://freesound.org/s/478073/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Ambience/drone_dark_01` | Freesound: Dark Planet - Dark Horror Thriller Atmo Drone | https://freesound.org/s/609149/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Human/body_fall_01` | Freesound: BODY FALL - V HVY - DIRT | https://freesound.org/s/504626/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Human/melee_punch_06` | Freesound: Major punch | https://freesound.org/s/399183/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Human/grunt_pain_male_01` | Freesound: Voice_AdultMale_PainGrunts_09.wav | https://freesound.org/s/547209/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Human/grunt_pain_male_02` | Freesound: Male Grunting In Pain | https://freesound.org/s/464486/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Human/grunt_male_compilation_01` | Freesound: Male Grunts (kilka chrząknięć w jednym pliku) | https://freesound.org/s/256603/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Human/breathing_heavy_01` | Freesound: heavy breathing while running | https://freesound.org/s/456037/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Audio/Human/breathing_heavy_02` | Freesound: Heavy Breathing Man/Boy.WAV | https://freesound.org/s/321669/ | CC0 (Creative Commons 0) | MP3, podgląd HQ (oryginał wymaga logowania) |
| `Assets/_Project/Textures/Ground/stone_tiles_02/` | Stone Tiles 02 (nieregularne, szare płyty kamienne, ok. 2 x 2 m) | https://polyhaven.com/a/stone_tiles_02 | CC0 | `diff`, `nor_gl`, `arm`, `disp` |
| `Assets/_Project/Textures/Ground/large_grey_tiles/` | Large Grey Tiles (duże, zwietrzałe szare płyty, ok. 3 x 3 m) | https://polyhaven.com/a/large_grey_tiles | CC0 | `diff`, `nor_gl`, `arm`, `disp` |
| `Assets/_Project/Audio/Ambience/night_insects_loop_01.ogg` | Freesound: Crickets At Night - Raw sound (OGG 44,1 kHz, stereo) | https://freesound.org/s/522299/ | CC0 (Creative Commons 0) | podgląd OGG, pętla z płynnym crossfade |
| `Assets/_Project/Audio/Creatures/owl_hoot_01.ogg` | Freesound: Owl hoots (OGG 44,1 kHz, mono) | https://freesound.org/s/277323/ | CC0 (Creative Commons 0) | podgląd OGG, przycięty do połączenia pohukiwań |
| `Assets/_Project/Audio/Ambience/war_drum_loop_01.ogg` | Freesound: War Drum Loop (OGG 44,1 kHz, stereo) | https://freesound.org/s/274223/ | CC0 (Creative Commons 0) | podgląd OGG, warstwa bębnów pościgu |
| `Assets/_Project/Audio/Ambience/horde_war_drums_loop_01.ogg` | OpenGameArt: Horde War Drums loop (OGG 44,1 kHz, stereo) | https://opengameart.org/content/horde-war-drums-loop | CC0 | warstwa bębnów pościgu |
| `Assets/_Project/Models/Props/hideout_door/hideout_door.fbx` | Drzwi kryjówki z desek i rygiel (Blender 5.1, `Tools/blender/props/hideout_door.py`) | własny model | — | tekstura skanu `wooden_crate_01` (Poly Haven, CC0) |
| `Assets/_Project/Resources/Hideouts/door_open.ogg` | OpenGameArt: Door open, door close, plik door-06 (OGG mono 44,1 kHz) | https://opengameart.org/content/door-open-door-close | CC0 | Iwan Gabovitch / qubodup |
| `Assets/_Project/Resources/Hideouts/door_close.ogg` | ten sam zestaw, door-01 | https://opengameart.org/content/door-open-door-close | CC0 | Iwan Gabovitch / qubodup |
| `Assets/_Project/Resources/Hideouts/door_bar.ogg` | ten sam zestaw, door-05 | https://opengameart.org/content/door-open-door-close | CC0 | Iwan Gabovitch / qubodup |
| `Assets/_Project/Resources/Hideouts/door_bang.ogg` | ten sam zestaw, door-03 | https://opengameart.org/content/door-open-door-close | CC0 | Iwan Gabovitch / qubodup |
| `Assets/_Project/Textures/Weather/T_RainStreaks.png` | Atlas 8 smug deszczu (512 x 512, po 64 x 512 px): spadające krople wody (szkło, IOR 1,333) wyrenderowane w Blenderze 5.1 (Cycles, migawka 1/60 s), oświetlone tylko HDRI pochmurnego nieba; alfa = pokrycie, szarość = połysk | własny render skryptem `Tools/blender/weather/rain_streaks.py`; HDRI Poly Haven „Cobblestone Parish Road” (https://polyhaven.com/a/cobblestone_parish_road) | CC0 | deszcz `Labyrinth/Rain` |
| `Assets/_Project/Textures/Weather/T_SmokeWisp_8x8.png` | Unity Labs „WispySmoke02”: flipbook 8 x 8 klatek symulowanego dymu (1024 x 1024) | https://unity.com/blog/engine-platform/free-vfx-image-sequences-flipbooks | CC0 | TGA zapisany jako PNG bez zmian; słupy dymu nad ogniskami |
| `Assets/_Project/Textures/Weather/T_SmokePuffs_2x2.png` | Kenney Particle Pack: kłęby `smoke_01`, `smoke_04`, `smoke_08`, `smoke_07` w atlasie 2 x 2 (po 512 px) | https://kenney.nl/assets/particle-pack | CC0 | dymy dalekich pożarów |
| `Assets/_Project/Resources/Blood/blood_drops.png` | Screaming Brain Studios, Horror Texture Pack (512 x 512): plamy `Horror_Stain_01-03` przycięte, przyciemnione i złożone w atlas 2 x 2 (1024 px; czwarta to obrócona `01`) | https://opengameart.org/content/horror-texture-pack | CC0 (License.txt w paczce) | krople krwi z tropu rannego gracza, materiał `M_BloodDrops` |
| `Assets/_Project/Resources/Footprints/T_Footprints.png` | Atlas 2 x 2 odcisków w popiele (1024 px: but z bieżnikiem i bosa stopa, lewa i prawa; jasny wał wypchniętego popiołu, ciemna ubita podeszwa, ziarno i drobiny z szumu) wyrenderowany z góry w Blenderze 5.1 (Eevee, materiały emisyjne) | własny render skryptem `Tools/blender/footprints/make_prints.py` | własny | ślady stóp w Popielisku, materiał `M_Footprints` (menu `Tools/Labyrinth/Footprints/Build Footprint Assets`) |
| `Assets/_Project/Textures/Weather/T_FallingLeaves_4x4.png` | ambientCG Leaf Set 030: 16 suchych liści dębu w atlasie 4 x 4; kolor z mapą `Opacity` w kanale alfa, zmniejszone do 512 px | https://ambientcg.com/a/LeafSet030 | CC0 | spadające liście Martwego Lasu `Labyrinth/FallingLeaves` |
| `Assets/_Project/Audio/Weather/rain_heavy_loop_01.ogg` | OpenGameArt: Amb Rain Loop 2, wycinek 626–726 s, filtr górnoprzepustowy 35 Hz, −23 dBFS RMS | https://opengameart.org/content/amb-rain-loop-2 | CC0 | pętla ulewy, 2D |
| `Assets/_Project/Audio/Weather/rain_light_loop_01.ogg` | Freesound: Slowly Raining Loop (to samo nagranie co `Ambience/rain_loop_01`), filtr 60 Hz, −29 dBFS RMS | https://freesound.org/s/177479/ | CC0 (Creative Commons 0) | pętla mżawki, 2D |
| `Assets/_Project/Audio/Weather/thunder_close_01.ogg` | OpenGameArt: 100 CC0 SFX #2, `thunder_01`, filtr 25 Hz | https://opengameart.org/content/100-cc0-sfx-2 | CC0 | grzmot bliski |
| `Assets/_Project/Audio/Weather/thunder_close_02.ogg` | OpenGameArt: Rain + Long Thunder (`Ambience/thunder_rain_02`), 21,2–44,4 s, deszcz odjęty widmowo | https://opengameart.org/content/rain-long-thunder | CC0 | grzmot bliski |
| `Assets/_Project/Audio/Weather/thunder_close_03.ogg` | OpenGameArt: Rain and Thunders, plik Dark_Rainy_Night, 33–51,5 s, deszcz odjęty widmowo | https://opengameart.org/content/rain-and-thunders | CC0 | grzmot bliski |
| `Assets/_Project/Audio/Weather/thunder_far_01.ogg` | ten sam plik Dark_Rainy_Night, 51–64,5 s, filtr dolnoprzepustowy 1,8 kHz | https://opengameart.org/content/rain-and-thunders | CC0 | grzmot daleki |
| `Assets/_Project/Audio/Weather/thunder_far_02.ogg` | Freesound: Rain distant thunder.wav (`Ambience/thunder_distant_01`), 31–51 s, odszumiony, filtr 1,2 kHz | https://freesound.org/s/478073/ | CC0 (Creative Commons 0) | grzmot daleki |
| `Assets/_Project/Audio/Weather/thunder_far_03.ogg` | `thunder_close_02` zwolniony 1,2 x i stłumiony do 900 Hz | https://opengameart.org/content/rain-long-thunder | CC0 | grzmot daleki |
| `Assets/_Project/Resources/Supplies/Stone.fbx`, `StoneSurface.mat` | Poly Haven Stone 01, poziom LOD1 skanu (`Models/Props/stone_01`), zmniejszony do 9,5 cm w `Tools/blender/props/throwables.py`; materiał to kopia `M_Prop_stone_01` | https://polyhaven.com/a/stone_01 | CC0 | kamień do rzucania |
| `Assets/_Project/Resources/Supplies/Flare.fbx`, `Chalk.fbx` | własne modele z `Tools/blender/props/throwables.py`: flara drogowa 25 cm z nasadką, dwa starte kawałki kredy | projekt | własny | flara, kreda |
| `Assets/_Project/Textures/Items/Plastic014B_1K_*` | ambientCG Plastic 014 B (pomarańczowo-czerwony porysowany plastik), 1K: Color, NormalGL; `MetallicSmoothness.png` policzony z mapy Roughness | https://ambientcg.com/view?id=Plastic014B | CC0 | korpus flary |
| `Assets/_Project/Textures/Items/Plaster002_1K_*` | ambientCG Plaster 002 (biały szorstki tynk), 1K: Color, NormalGL; `MetallicSmoothness.png` z mapy Roughness | https://ambientcg.com/view?id=Plaster002 | CC0 | kreda |
| `Assets/_Project/Audio/Items/stone_impact_01.ogg` … `_06.ogg` | OpenGameArt: 75 CC0 breaking/falling/hit sfx (rubberduck), `rock_falling_02`, `_04`, `_05`, `_07`, `_08` i `rock_hit_01`, przycięte, filtr 90 Hz, szczyt −1,5 dBFS | https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx | CC0 | uderzenia kamienia |
| `Assets/_Project/Audio/Items/flare_ignite_01.ogg` | OpenGameArt: Flare ignition, filtr 120 Hz | https://opengameart.org/content/flare-ignition | CC0 | zapalenie flary |
| `Assets/_Project/Audio/Items/flare_burn_loop_01.ogg` | OpenGameArt: Fireplace Sound loop, filtr 350 Hz, wzmocniony syk, miękko ścięte trzaski, pętla z 1-sekundowym przenikaniem | https://opengameart.org/content/fireplace-sound-loop | CC0 | palenie flary |
| `Assets/_Project/Audio/Items/chalk_stroke_01.ogg`, `_02.ogg` | OpenGameArt: drawing with chalk (sinny), `chalk_drawing_01`, `chalk_drawing_02`, przycięte, filtr 150 Hz | https://opengameart.org/content/drawing-with-chalk | CC0 | kreda po murze |
| `Assets/_Project/Resources/Barriers/Gate.fbx`, `Collapse.fbx` | własne: `Tools/blender/props/barriers.py` (krata, prowadnice i nadproże na skanach `rusty_iron` i `wet_wood`; podpora, wiszące ciosy i zwał z ciosów `Models/Props/rubble`) | — | własne | pakiet Z |
| `Assets/_Project/Audio/Barriers/gate_slam_01.ogg` … `_03.ogg` | OpenGameArt: Iron Door (themightyglider) w zwykłym i połowicznym tempie, pod nim `metal_hit_02`/`_03`/`_06` i `metal_falling_01`/`_02` z 75 CC0 breaking/falling/hit sfx (rubberduck) oraz `clank1` z Mechanical sounds (BMacZero); warstwy z zanikiem, filtr 45 Hz | https://opengameart.org/content/iron-door, https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx, https://opengameart.org/content/mechanical-sounds | CC0 | zatrzaśnięcie kraty |
| `Assets/_Project/Audio/Barriers/gate_release_01.ogg`, `gate_lift_loop_01.ogg`, `gate_raised_01.ogg`, `gate_pry_loop_01.ogg` | OpenGameArt: Chain winch sounds (bart), `Marker 2` (przyspieszony), `#9` (pętla korby), `#7` z `clank1`, `#8` w tempie 0,45 z `rattle1` (BMacZero) jako zgrzyt łomu | https://opengameart.org/content/chain-winch-sounds, https://opengameart.org/content/mechanical-sounds | CC0 | łańcuch, korba, podważanie kraty |
| `Assets/_Project/Audio/Barriers/beam_crack_01.ogg`, `_02.ogg`, `collapse_01.ogg`, `collapse_settle_01.ogg` | OpenGameArt: 75 CC0 breaking/falling/hit sfx (rubberduck), `wood_breaking_01`–`_04` z `wood_hit_03`; `rock_breaking_*` i `rock_falling_*` zwolnione (0,3–0,95) i ułożone w czasie | https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx | CC0 | wybicie belki, zawał |
| `Assets/_Project/Audio/Interactions/stone_throw_whoosh_01.ogg` | OpenGameArt: Air whoosh, fragment 0,05–0,70 s, mono OGG 44,1 kHz, szczyt znormalizowany, krótkie zaniki na krawędziach | https://opengameart.org/content/air-whoosh | CC0 | świst rzutu |
| `Assets/_Project/Audio/Interactions/stone_gravel_impact_01.ogg` | OpenGameArt: Various Sound Effects, `small_rock_impact.wav`, mono OGG 44,1 kHz, szczyt znormalizowany | https://opengameart.org/content/various-sound-effects-0 | CC0 | uderzenie kamienia o żwir |
| `Assets/_Project/Audio/Interactions/stone_water_impact_01.ogg`, `Assets/_Project/Audio/Interactions/stone_water_impact_02.ogg` | OpenGameArt: Water Splash and sand footsteps, `splash1_0.wav`, `splash2_0.wav`, mono OGG 44,1 kHz, przycięte i znormalizowane | https://opengameart.org/content/water-splash-and-sand-footsteps | CC0 | kamień wpadający do wody |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_01.ogg`, `Assets/_Project/Audio/Interactions/sketchbook_page_flip_02.ogg`, `Assets/_Project/Audio/Interactions/sketchbook_page_flip_03.ogg`, `Assets/_Project/Audio/Interactions/sketchbook_page_flip_04.ogg`, `Assets/_Project/Audio/Interactions/sketchbook_page_flip_05.ogg`, `Assets/_Project/Audio/Interactions/sketchbook_page_flip_06.ogg`, `Assets/_Project/Audio/Interactions/sketchbook_page_flip_07.ogg`, `Assets/_Project/Audio/Interactions/sketchbook_page_flip_08.ogg`, `Assets/_Project/Audio/Interactions/sketchbook_page_flip_09.ogg`, `Assets/_Project/Audio/Interactions/sketchbook_page_flip_10.ogg` | OpenGameArt: 10 Book Page Flips (StarNinjas), wszystkie 10 krótkich przewrotek stron, mono OGG 44,1 kHz, znormalizowane | https://opengameart.org/content/10-book-page-flips | CC0 | kartki szkicownika |
| `Assets/_Project/Audio/Interactions/sketchbook_pencil_write_01.ogg` | OpenGameArt: Pencil Sounds, `pencil_write.ogg`, mono OGG 44,1 kHz, szczyt znormalizowany | https://opengameart.org/content/pencil-sounds | CC0 | ołówek rysujący trasę |
| `Assets/_Project/Audio/Interactions/trader_wall_knock_01.ogg` | OpenGameArt: Various Sound Effects, `tap_stone.wav`, mono OGG 44,1 kHz, szczyt znormalizowany | https://opengameart.org/content/various-sound-effects-0 | CC0 | stuk w mur handlarza |
| `Assets/_Project/Audio/Interactions/trader_coin_clink_01.ogg` | OpenGameArt: Coin Drop, fragment 0,35–1,25 s, mono OGG 44,1 kHz, znormalizowany | https://opengameart.org/content/coin-drop | CC0 | brzęk udanej wymiany |
| `Assets/_Project/Audio/Interactions/trader_shutter_slide_01.ogg` | OpenGameArt: Iron Door, mono OGG 44,1 kHz, szczyt znormalizowany | https://opengameart.org/content/iron-door | CC0 | przesuwana klapa szczeliny |
| `Assets/_Project/Audio/Interactions/blood_drip_01.ogg` | OpenGameArt: Dripping water loop, pojedynczy spadek wycięty z 1,55–2,70 s, mono OGG 44,1 kHz, znormalizowany | https://opengameart.org/content/dripping-water-loop | CC0 | cichy dźwięk kropli krwi |
| `Assets/_Project/VFX/Resources/muzzle_01.png` … `muzzle_04.png` | Kenney Particle Pack: cztery klatki błysku wylotowego (512 px, czarne tło, dodawanie) | https://kenney.nl/assets/particle-pack | CC0 | błysk strzału |
| `Assets/_Project/VFX/Resources/smoke_01.png`, `smoke_04.png`, `smoke_08.png` | Kenney Particle Pack | https://kenney.nl/assets/particle-pack | CC0 | dym |
| `Assets/_Project/VFX/Resources/shift_dust_2x2.png` | Unity Labs „WispySmoke02” (ten sam flipbook co `Textures/Weather/T_SmokeWisp_8x8.png`): klatki 3, 21, 38 i 55 powiększone do 256 px, rozmyte, na białym tle z miękkim brzegiem, w atlasie 2 x 2; przetwarza `Tools/vfx/shift_dust.py` | https://unity.com/blog/engine-platform/free-vfx-image-sequences-flipbooks | CC0 | pył Przesunięcia (`ShiftDust`) |
| `Assets/_Project/VFX/Shell/shell_casing.fbx`, `VFX/Resources/Shell.prefab` | własny model z Blendera, skan mosiądzu Brass Pot 02 | https://polyhaven.com/a/brass_pot_02 | własny + CC0 | łuska |
| `Assets/_Project/VFX/Resources/shell_tick.ogg` | Bell dings/chimes (PWL), skrócony, przyspieszony i filtrowany fragment bell_ding4 | https://opengameart.org/content/bell-dingschimes | CC0 | odbicie łuski |
| `Assets/_Project/VFX/Resources/dirt_02.png`, `dirt_01.png`, `scorch_01.png` | Kenney Particle Pack | https://kenney.nl/assets/particle-pack | CC0 | odpryski, iskry, ślad |
| `Assets/_Project/VFX/Resources/ShotMask.shader` | własny shader URP | projekt | własny | maski efektów |
| `Assets/_Project/Audio/Ambience/marsh_frogs_insects_01.ogg` | Freesound: Lilipads and frogs at night (Danjocross), wysokiej jakości podgląd znormalizowany i przekonwertowany do OGG | https://freesound.org/s/503206/ | CC0 (Creative Commons 0) | OGG 44,1 kHz stereo; żaby i owady Mglistych Mokradeł |
| `Assets/_Project/Audio/Ambience/forest_branch_creak_01.ogg` | OpenGameArt: Tree Creaking (AntumDeluge), oczyszczony i znormalizowany plik OGG | https://opengameart.org/content/tree-creaking | CC0 | OGG 44,1 kHz mono; skrzypiące gałęzie Martwego Lasu |
| `Assets/_Project/Audio/Ambience/forest_leaves_rustle_01.ogg` | Freesound: Ext-amb Leaves-Rustle-in-tree (nmscher), wysokiej jakości podgląd znormalizowany i przekonwertowany do OGG | https://freesound.org/s/85570/ | CC0 (Creative Commons 0) | OGG 44,1 kHz mono; krótka warstwa zapętlana z crossfade |
| `Assets/_Project/Audio/Ambience/heartbeat_dread_loop_01.ogg` | OpenGameArt: Heartbeat sounds (bart), wolna pętla `heartbeat_slow_0.wav`, głośność podniesiona o 8 dB i przekonwertowana do OGG | https://opengameart.org/content/heartbeat-sounds | CC0 | OGG 44,1 kHz stereo; warstwa bicia serca przy wysokiej grozie |
| `Assets/_Project/Audio/Ambience/dusk_bell_01.ogg` | OpenGameArt: Bell dings/chimes (PWL), `bell_ding4.wav`, głośność podniesiona o 8 dB i przekonwertowana do mono OGG | https://opengameart.org/content/bell-dingschimes | CC0 | OGG 44,1 kHz mono; pojedynczy dzwon przestrzenny przy zmierzchu |
| `Assets/_Project/Audio/Cultists/cultist_ritual_chant_loop_01.ogg` | OpenGameArt: Creepy Incoherent Chanting (OwlishMedia), publiczny podgląd OGG | https://opengameart.org/content/creepy-incoherent-chanting | CC0 | 41,185 s; chant rytuału Wyznawców |
| `Assets/_Project/Models/Props/bell_tripwire/` | Linka z dzwonkami Łowców: `tripwire_stake.fbx` kołek z sznurkiem (588 tr.), `tripwire_cord_1m.fbx` skręcony sznurek 1 m (584 tr.), `tripwire_bell.fbx` kuty dzwonek z sercem na sznurku (1354 tr.) | własny model, skrypt Blendera `Tools/blender/props/bell_tripwire.py` | CC0 | skany `wet_wood`, `dirty_cloth`, `brass_pot_02` (Poly Haven, CC0), bez nowych tekstur |
| `Assets/_Project/Audio/Traps/trap_bells_01.ogg`, `trap_bells_02.ogg` | Freesound: Japan_Kashiwa_Shrine_Ringing_Small_Bells.wav (RutgerMuller), podgląd HQ, fragmenty 18,75–20,95 s i 63,55–65,95 s, fade-out, normalizacja ok. −1 dBFS | https://freesound.org/people/RutgerMuller/sounds/364846/ | CC0 | OGG 44,1 kHz mono |
| `Assets/_Project/Audio/Traps/trap_bells_03.ogg` | Freesound: tinkling_brass_bells.wav (mannhawks), podgląd HQ, 0,58–2,43 s, fade-out, ok. −0,9 dBFS | https://freesound.org/people/mannhawks/sounds/147898/ | CC0 | OGG 44,1 kHz mono |
| `Assets/_Project/Audio/Traps/trap_bell_tink_01.ogg` | Freesound: Bell 4.5x5.5cm 3 (Sadiquecat), podgląd HQ, 0–0,7 s, −6 dBFS; cichy brzęk przy rozbrajaniu | https://freesound.org/people/Sadiquecat/sounds/801803/ | CC0 | OGG 44,1 kHz mono |
| `Assets/_Project/Audio/Creatures/hunter_whistle_01.ogg` | OpenGameArt: Steam whistle, `steamwhistle_0.wav`, znormalizowany i przekonwertowany do mono OGG | https://opengameart.org/content/steam-whistle | CC0 | OGG 44,1 kHz mono; przestrzenny sygnał gwizdka Łowcy |
| `Assets/_Project/Audio/Creatures/hunter_horn_01.ogg` | OpenGameArt: Their Coming (generic horn sound), `theircoming3_0.ogg`, przekonwertowany do mono OGG | https://opengameart.org/content/their-coming-generic-horn-sound | CC0 | OGG 44,1 kHz mono; przestrzenny róg wezwania Łowców |
| `Assets/_Project/Audio/WorldEvents/gate_slam_01.ogg` | OpenGameArt: Stone Door (bonebrah), plik wykorzystany jako dźwięk zatrzaśnięcia bramy | https://opengameart.org/content/stone-door | CC0 | OGG 44,1 kHz mono; przestrzenny dźwięk bramy |
| `Assets/_Project/Audio/WorldEvents/shift_scrape_01.ogg` | OpenGameArt: `stone_rock_or_wood_moved_no_tick` (omegagreg, pauliuw), źródłowy MP3 przekonwertowany do mono OGG | https://opengameart.org/content/stonerockorwoodmovednotick | CC0 | OGG 44,1 kHz mono; krótki zgrzyt Przesunięcia |

Oznaczenia map: w plikach z Poly Haven `arm` to AO w kanale R, szorstkość w G i metaliczność w B, a `nor_gl` to mapa normalnych w konwencji OpenGL. W plikach z ambientCG każda mapa jest osobnym plikiem, a `NormalGL` to również konwencja OpenGL.

- `Resources/Sketchbook/FieldBook.png` - ImageGen, original field notebook paper, graphite stroke and five hand-drawn map symbols.

- `Assets/_Project/Textures/Items/T_ChalkMarks.png` — sześć znaków kredy, własny atlas RGBA 2048 × 1024, wygenerowane w OpenAI ImageGen.
- `Assets/_Project/Textures/Vignettes/T_ChalkTally.png` — kreski kredy liczące dni (winiety, kamienie przy bramach): własny atlas RGBA 2048 × 1024 (4 × 2: od jednej do czterech kresek i cztery piątki), złożony skryptem `Tools/vignettes/tally_atlas.py` z prawdziwych pociągnięć kredy z `T_ChalkMarks.png` (wycięte, wygładzone na końcach, pocienione, obrócone); bez nowych źródeł.

## Obrazy wejściowe pakietu N

Własne projekty wygenerowane w OpenAI ImageGen. Każdy PNG RGBA w `Tools/trellis/inputs/` służy do rekonstrukcji jednego modelu.

- `dead_ash.png`
- `dead_oak.png`
- `femur.png`
- `grotesque.png`
- `ono.png`
- `raven.png`
- `rubble_large.png`
- `rubble_medium.png`
- `rubble_small.png`
- `sarcophagus.png`
- `seated.png`
- `shrine.png`
- `skeleton.png`
- `skull.png`
- `trader_hand.png`

- `Assets/_Project/Resources/Barriers/Kit.asset` i `Assets/_Project/Materials/Props/M_BarrierDust.mat` — własne, wygenerowane w Unity przez BarrierKit.Build z materiałów Props, nagrań Audio/Barriers i atlasu Kenney T_SmokePuffs_2x2 (CC0).

## Kruki (pakiet AG, claude15)

- `Assets/_Project/Models/Wildlife/raven/raven_perched.fbx`, `raven_perched_lod.fbx`, `raven_flight.fbx`, `raven_flight_lod.fbx`, `T_Raven.png` — własny model kruka zbudowany kodem w Blenderze 5.1 (`Tools/blender/creatures/raven.py`): siedzący 581 tr. (LOD 184), w locie 600 tr. (LOD 208), rozpiętość 1,06 m, bez szkieletu (maski w kolorze wierzchołków dla shadera), tekstura 512 px malowana przez ten sam skrypt.
- `Assets/_Project/Shaders/LabyrinthRaven.shader`, `Assets/_Project/Materials/Wildlife/M_Raven_Perched.mat`, `M_Raven_Flying.mat` — własne (materiały tworzy `Tools/Labyrinth/Wildlife/Build Raven Assets`).
- `Assets/_Project/Audio/Wildlife/raven_call_01.ogg`, `_02.ogg`, `_03.ogg` — głosy kruka: obniżone o 3–4,5 półtonu, przycięte i znormalizowane (sox) wersje plików CC0 już opisanych wyżej: `crow_caw_03` (Freesound 813115, qubodup), `crow_caw_01` (Freesound 855095), `crow_caw_04` (Freesound 361470, Jofae). Licencja CC0. Freesound zwraca 403 dla pobierania bez konta, więc nie pobierano nowych plików z Freesound.
- `Assets/_Project/Audio/Wildlife/raven_wings_01.ogg`, `raven_wings_02.ogg` — trzepot skrzydeł przy zrywaniu się stada: OpenGameArt „Large Wings Flap” (AntumDeluge), `wings_flap_large.ogg`, https://opengameart.org/content/large-wings-flap, CC0; przycięte do 1,7 s i 1,2 s (druga wersja przyspieszona 1,25×), mono OGG 44,1 kHz.

## Szczątki do winiet

- `Assets/_Project/Models/Props/Generated/remains/remains_skeleton.fbx` i `remains_seated.fbx` — lokalny TRELLIS.2 z własnych obrazów ImageGen `Tools/trellis/inputs/skeleton.png` i `seated.png`. Oczyszczenie, wygładzenie, LOD, UV i wypalenie map w Blenderze 5.1 (`Tools/blender/props/remains.py`, claude13 i gpt2).
- W tym samym katalogu `textures/remains_{skeleton,seated}_{diff,nor_gl,arm}_1k.png` oraz materiały `Assets/_Project/Materials/Props/M_Prop_remains_{skeleton,seated}.mat`. Własne mapy 1024² z wypalonymi normalnymi oraz skanami Poly Haven CC0 [Brown Mud 03](https://polyhaven.com/a/brown_mud_03) i [Hessian 230](https://polyhaven.com/a/hessian_230) w materiale zabrudzeń i tkaniny. ARM zawiera okluzję, szorstkość i metaliczność.
- `Assets/_Project/Models/Props/Generated/trader_hand/trader_hand.fbx`, `textures/trader_hand_{diff,nor_gl,arm}_1k.png`, `Assets/_Project/Materials/Props/M_Prop_trader_hand.mat` i `Assets/_Project/Resources/Trade/trader_hand.prefab` — ręka handlarza: lokalny TRELLIS.2 z własnego obrazu ImageGen `Tools/trellis/inputs/trader_hand.png`; oczyszczenie, LOD, UV i wypalenie map 1024² w Blenderze 5.1 tym samym skryptem `Tools/blender/props/remains.py` (claude13 i sesja „Claude” z pakietu X). Rękaw z tego samego skanu Poly Haven CC0 [Hessian 230](https://polyhaven.com/a/hessian_230), brud z [Brown Mud 03](https://polyhaven.com/a/brown_mud_03).

## Martwe drzewa — dąb i jesion

- `Assets/_Project/Models/Props/Generated/dead_trees/{dead_oak,dead_oak_b,dead_ash,dead_ash_b}.fbx` — własne obrazy ImageGen `Tools/trellis/inputs/{dead_oak,dead_ash}.png`, lokalna rekonstrukcja TRELLIS.2, obróbka i warianty w Blenderze 5.1 (`Tools/blender/props/dead_trees.py`).
- W tym samym katalogu `textures/{dead_oak,dead_ash}_{diff,nor_gl,arm}_1k.png` — wypalenie z wygładzonych siatek i skanów Poly Haven [Bark Brown 01](https://polyhaven.com/a/bark_brown_01) i [Rough Wood](https://polyhaven.com/a/rough_wood), oba CC0. ARM zawiera okluzję, szorstkość i metaliczność.
- `Assets/_Project/Materials/Props/M_Prop_{dead_oak,dead_ash}.mat` — własne materiały Unity generowane przez `DeadTreeModelBuilder`, współdzielone przez warianty gatunku.

### Dzielnica Łowców (AO)

`Assets/_Project/Models/Props/HunterQuarter/` — własne modele CC0 z Blendera 5.1 (`Tools/blender/props/hunter_quarter.py`), trzy LOD w każdym FBX. Rusztowania `Scaffold`, `LowScaffold`, kładki `Walk`, `Bend`, `Break`. Skany CC0 z Poly Haven w `textures/` (diff, nor_gl, arm, 1K) to [rough_wood](https://polyhaven.com/a/rough_wood) na deskach, [hessian_230](https://polyhaven.com/a/hessian_230) na zwojach lin, [rusty_metal_02](https://polyhaven.com/a/rusty_metal_02) na okuciach i [rough_linen](https://polyhaven.com/a/rough_linen) na płótnie. `antlers.png` to własny znak poroża wypieczony w Blenderze na tym lnie, CC0.

Pozostałe modele AO w tym samym katalogu to sztandar `Standard`, płachta `Drape`, zapora `Stakes`, czatownia `Watch`, zapasy `Stores` i stojak `Trophies` (korzysta też z istniejącego materiału `bone` z `Models/Props/bones`).

`Assets/_Project/Models/Props/Catwalks/Catwalks.fbx` — własne moduły kładek Łowców (AO część 3, claude8) z Blendera 5.1 (`Tools/blender/props/catwalks.py`), trzy LOD: przęsło nad filarem `CatwalkSpan`, przęsło z otwartą tylną poręczą `CatwalkSpanOpen`, rampy `CatwalkRamp05` i `CatwalkRamp10`, drabiny `CatwalkLadder08`, `CatwalkLadder10` i `CatwalkLadder12`. Pomocnicze funkcje i tekstury (rough_wood, hessian_230) są te same co w `hunter_quarter.py`, CC0.

## Blade Mury (muse5)

- `Assets/_Project/Models/Props/BladeMury/{BonePileSmall,BonePileMedium,BonePileLarge,OssuaryPanel,PaleFlowers,SarcophagusClosed,SarcophagusOpen,ShrineStele,DustDrift,ClothStrips}.fbx` — własne modele z Blendera 5.1 (`Tools/blender/props/blade_mury.py`), trzy LOD w każdym FBX. Kopce kości i czaszki w panelu ossuaryjnym przestawiają istniejące modele `Models/Props/bones/` i `Models/Props/skull/` (własne, skrypty `bones.py` i `skull.py`).
- `Assets/_Project/Models/Props/BladeMury/textures/white_stone_{diff,nor_gl,arm}_1k.jpg` i `chalk_{diff,nor_gl,arm}_1k.jpg` — wybielone w skrypcie kopie skanu CC0 [Large Sandstone Blocks 01](https://polyhaven.com/a/large_sandstone_blocks_01) z Poly Haven (oryginał 2K w `Textures/Stone/large_sandstone_blocks_01/`).
- `Assets/_Project/Models/Props/BladeMury/textures/flower_diff_1k.png` (oraz płaskie `flower_nor_gl_1k.png`, `flower_arm_1k.png`) — karta bladej rośliny z okazu `flower_source.png` wygenerowanego w tej sesji generatorem obrazów (muse5); czarne tło zamienione na alfę w skrypcie `blade_mury.py`. Własne.
- Pasy tkaniny używają skanu CC0 [rough_linen](https://polyhaven.com/a/rough_linen) z `Models/Props/HunterQuarter/textures/`.
- Materiały `M_Prop_BM_{white_stone,chalk,pale_cloth,flower}.mat` tworzy menu `Tools/Labyrinth/Build Blade Mury Models` (`Editor/Props/BladeMuryBuilder.cs`).

## Głębia (muse6)

- `Assets/_Project/Models/Props/Glebia/{ShardSmall,Shard,SpikeCluster,Monolith,FloatingCluster,CrackedArch,BlackPool}.fbx` — własne modele z Blendera 5.1 (`Tools/blender/props/glebia.py`), trzy LOD w każdym FBX.
- `Assets/_Project/Models/Props/Glebia/textures/black_stone_{diff,arm,nor_gl,veinmask,emissive}_1k.png` oraz kopie w `Assets/_Project/Textures/Stone/glebia_black/T_Glebia_black_stone_*_1k.png` — czarny mokry kamień i świecące żyły wyprowadzone w tym samym skrypcie ze skanu CC0 Rock064 (ambientCG, oryginał w `Textures/Stone/Rock064/`). Własne przetworzenie skanu CC0.
- `Assets/_Project/Textures/World/T_GlebiaSky_2k.png` — obce niebo (złe gwiazdy, drugi przygaszony księżyc) malowane w `glebia.py`. Własne.
- Materiały `M_Glebia_BlackStone`, `M_Glebia_VeinStone` (`Materials/Props/`), `M_Glebia_BlackWater` i `M_Glebia_Sky` (`Materials/World/`) tworzy skrypt edytora `AgentScripts/muse6/import_glebia.cs`.

## Popielisko (muse3)

- `Assets/_Project/Models/Props/Popielisko/{BeamLean,BeamFallen,AshDriftSmall,AshDriftMedium,AshDriftLarge,EmberStrip,BurntCart,BurntFurniture,ScorchedStump,FallenTrunkScorched,CultBrazier,GateFrameBurnt}.fbx` — własne modele z Blendera 5.1 (`Tools/blender/props/popielisko.py`), trzy LOD w każdym FBX.
- `Assets/_Project/Models/Props/Popielisko/textures/burned_ground_01_{diff,nor_gl,arm}_1k.jpg` — skan CC0 [Burned Ground 01](https://polyhaven.com/a/burned_ground_01) z Poly Haven (popiół i grunt).
- `Assets/_Project/Models/Props/Popielisko/textures/dark_wooden_planks_{diff,nor_gl,arm}_1k.jpg` — skan CC0 [Dark Wooden Planks](https://polyhaven.com/a/dark_wooden_planks) z Poly Haven (zwęglone drewno, przyciemnione materiałem). Żelazo kosza używa skanu CC0 [Rusty Metal 02](https://polyhaven.com/a/rusty_metal_02) z `Models/Props/HunterQuarter/textures/`.
- `ember_cracks_1k.png`, `falling_ash_2x2.png` (atlas 2x2) i `soot_decal_1k.png` w tym samym folderze — własne, wypieczone w Blenderze 5.1 tym samym skryptem (żar, opadający popiół, sadza na mur).
- Materiały `M_Prop_Popielisko_{charred_wood,ash,soot_iron,ember}.mat` i `M_Popielisko_AshGround.mat` tworzy menu `Tools/Labyrinth/Build Popielisko Models` (`Editor/Props/PopieliskoBuilder.cs`).

## Pakiet AI — nagrania CC0

- `Assets/_Project/Audio/Human/whisper_01.wav` i `whisper_02.wav` — [Ghost Whispers, IENBA](https://freesound.org/people/IENBA/sounds/656439/), CC0. Dwa wycinki podglądu HQ, mono, łagodne wejście i wyjście.
- `Assets/_Project/Audio/Interactions/flashlight_switch_01.wav` — [Light Switch Turn On And Off SFX, FunnyDude](https://opengameart.org/content/light-switch-turn-on-and-off-sfx-0), CC0. Pojedynczy przełącznik z `light_switch_turn_off.mp3`.
- `Assets/_Project/Audio/Interactions/bandage_rustle_01.wav` — [Fabric Rustling, Iochi Glaucus](https://opengameart.org/content/fabric-rustling), CC0. Fragment 2,335–3,575 s.
- `Assets/_Project/Audio/Interactions/ui_hover_01.wav` i `ui_click_01.wav` — [51 UI sound effects, Kenney](https://opengameart.org/content/51-ui-sound-effects-buttons-switches-and-clicks), CC0. Źródła `rollover2.wav` i `click1.wav`.

Skrypt `python Tools/audio/cues.py` odtwarza sześć plików w `Logs/audio-cues`. Pozostałe 161 nagrań zachowuje dotychczasowe źródła i licencje. Obróbkę opisuje [raport pomiarów](docs/audio-pomiar.md).

## Ikona aplikacji i logo powitalne

- `Assets/_Project/Textures/UI/app_icon_1024.png` — wygenerowane w ImageGen (gpt3).
- `Assets/_Project/Textures/UI/splash_logo_1024.png` — wygenerowane w ImageGen (gpt3) na podstawie ikony aplikacji.
