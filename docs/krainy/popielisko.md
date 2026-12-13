# Popielisko — arkusz krainy dla integratora

Kraina z tabeli w `DESIGN.md` rozdz. 3.5: start ok. **2,5 km** (wiersz regionu ok. 7 przy regionie 384 m), „okopcone mury, popiół pada jak śnieg, żar w szczelinach”, mieszkańcy: **Wyznawcy**, ślady stóp w popiele zdradzają każdego. Nastrój: po wielkim pożarze, jeszcze ciepło, szaro na szarym, pomarańcz tylko tam, gdzie żarzy się żar. Ten arkusz daje dokładne liczby do wpisania w `LandProfiles`, `LandAtmospheres`, `LandKind` i wystrój komór. Modele: `Assets/_Project/Models/Props/Popielisko/` (skrypt `Tools/blender/props/popielisko.py`, materiały menu `Tools/Labyrinth/Build Popielisko Models`).

## 1. `LandKind` i zasięg

- Nowa wartość `LandKind.Popielisko` (po `HunterQuarter`), polska nazwa „Popielisko”.
- `LandMap`: wiersze regionu ≥ 7 głównie Popielisko (jak Martwy Las w wierszach 2–3: co czwarty region z hasza zostaje poprzednią krainą), głębiej wymieszane z Dzielnicą Łowców i Martwym Lasem. Region startowy bez zmian.

## 2. `LandProfile` (strona labiryntu, wzór: Martwy Las)

Woda stojąca: brak.

| Pole | Wartość |
|---|---|
| `FloodShare` | 0 |
| `FloodNoiseScale` | 34 (bez znaczenia) |
| `FloodDepth` | 0,3 (bez znaczenia) |
| `WaterSurface` | −0,04 (bez znaczenia) |
| `IslandChance` | 0 |
| `ChamberReeds` | 0 |

Kamień: okopcony, ciepłoszary, prawie bez koloru, sadza w spoinach i zacieki po dymie.

| Pole | Wartość |
|---|---|
| `StoneTint` | (0,62; 0,58; 0,54; 1) |
| `StoneSaturation` | 0,05 |
| `StainColor` | (0,22; 0,20; 0,19; 1) |
| `MossAmount` | 0,02 |
| `MossTopReach` | 0,30 |
| `WetBase` | 0,25 |
| `TideHeight` | 0 |
| `TideColor` | (0,30; 0,28; 0,25; 1) |
| `MossColor` | (0,18; 0,17; 0,16; 1) |
| `LichenColor` | (0,68; 0,66; 0,62; 1) — w grze wpisane (0,72; 0,66; 0,74): shader muru barwi porost ku (0,95; 1; 0,84) i szary z arkusza czytał się żółtozielono jak w Zarośniętych Murach; po kompensacie plamy są popielatoszare (muse10, zrzut dzienny) |
| `LichenAmount` | 0,35 |
| `MossSaturation` | 0 |
| `StreakAmount` | 1,25 |

Ogień na murze (drugie spojrzenie, muse25): bramkowane `_SootAmount` w shaderze ścian wzorem żył Głębi (0 poza Popieliskiem, więc inne krainy bez zmian) — języki sadzy rosnące od gruntu, okopcona stopa muru, krótsze liznięcia wyżej oraz blade, popękane plamy wypalone gorącem. `SootAmount` 1,1, `SootColor` (0,030; 0,027; 0,025), `SootBleachColor` (0,58; 0,55; 0,51).

Podłoże: dywan szarobiałego popiołu na zwęglonej ziemi. Od drugiego spojrzenia grunt startuje z osobnego materiału `M_LabyrinthGround_Ash` (flaga `UsesAshGround`, wzorem Wet/Dry): w slocie liści leży drobny proszek `snow_02` barwiony na szarość popiołu (zaspy przy murach z `LeavesAtWalls` i `LitterDrift`, cienka pokrywa na bruku z `LeavesScatter`/`LeavesCover`), a w slocie brudu zwęglona ziemia `burned_ground_01` z okruchami. Wcześniej popiół grał na teksturze suchych liści i z bliska czytał się jak brązowa ściółka.

| Pole | Wartość |
|---|---|
| `UsesDryGround` | true (zapas, gdy brakuje materiału popiołu) |
| `UsesAshGround` | true |
| `MudAmount` | 0,04 |
| `PuddleLevel` | 0,05 |
| `LeavesAtWalls` | 1,0 |
| `LeavesScatter` | 0,55 |
| `LeavesCover` | 0,85 |
| `LeavesColor` | (0,64; 0,62; 0,59; 1) |
| `LeavesSaturation` | 0,03 |
| `DirtAmount` | 0,50 |
| `DirtColor` | (0,20; 0,18; 0,16; 1) |
| `JointMoss` | 0,02 |
| `SoilMoss` | 0,02 |
| `SoilEdge` | 0,85 |
| `LitterDrift` | 0,22 |
| `Underfoot` | nowy `GroundCover.Ash` (integrator dodaje; do tego czasu `LeafLitter`) |
| `SunkTint` | (0,40; 0,38; 0,35; 1) |
| `ShoreStones` | 0 |
| `WaterLineBand` | 0,12 (bez znaczenia) |

Woda (bez znaczenia, wartości jak Martwy Las): `WaterDeep` (0,028; 0,037; 0,032), `WaterShallow` (0,09; 0,11; 0,07), `WaterAbsorption` 3,5, `WaterOpacity` 0,97, `WaterRipples` 0,35, `WaterReflection` 0,6, `WaterGlint` 3, `WaterSkyOcclusion` 0,25, `WaterRippleTile` −1, `WaterWallColor` alfa 0, `WaterShoreLine` −1, `WaterDuckweed` −1, `WaterLeaves` −1.

Roślinność: prawie nic żywego, tylko zwęglone łodygi.

| Pole | Wartość |
|---|---|
| `GrassAmount` | 0 (drugie spojrzenie: nic zielonego ani słomkowego) |
| `IvyThresholdShift` | 0,55 |
| `ReedRate` | 0 |
| `FernAmount` | 0 |
| `IvyLeafShare` | 0 (tylko gołe zwęglone łodygi) |
| `IvyStemScale` | 1,6 |
| `FoliageDryness` | 1,0 |
| `FoliageDryColor` | (0,16; 0,15; 0,14; 1) |

Wystrój i populacja: `Forest` = null (osobny `AshenDressing`, §4), `EnemySpotScale` 1,15, `GreatTreeScale` 0,30.

**Materiał gruntu dla śladów stóp (dla `muse4`):** `M_Popielisko_AshGround` w `Assets/_Project/Materials/Props/` (buduje `PopieliskoBuilder`), kolor sRGB **(0,62; 0,60; 0,57)**, tekstura `burned_ground_01_diff_1k.jpg` (Poly Haven, CC0). W grze grunt to kopia `Labyrinth/Ground` z powyższymi liczbami; ślad stopy ciemniejszy o mnożnik 0,55 i głębszy w normalnej, żywotność ok. 4 min (wiatr zasypuje).

## 3. `LandAtmosphere` (strona nieba, wzór: Martwy Las)

Powietrze: szara zawiesina popiołu, widać **35–60 m w dzień**, nocą żar jest jedynym ciepłym akcentem.

| Pole | Wartość |
|---|---|
| `FogScale` | 3,4 |
| `FogResponse` | 0,70 |
| `GroundFogShare` | 0,50 |
| `FogTint` | (0,82; 0,80; 0,77; 1) |
| `FogGroundShade` | 0,25 |
| `LightTint` | (0,98; 0,94; 0,88; 1) |
| `LightIntensity` | 0,78 |
| `Weather` | pochmurno 2,4; przejaśnienie 0,7; mgła 1,6; mżawka 0,25; deszcz 0,18; burza 0,22 |
| `WindScale` | 0,85 |
| `WetnessScale` | 0,30 |
| `FallingLeaves` | 0 (zamiast tego opad popiołu, §6) |
| `Dryness` | 1,0 |
| `NightLift` | 0,08 |
| `NightTint` | (0,55; 0,52; 0,50; 1) |

## 4. Wystrój: co gdzie i ile

Modele (FBX, w środku `_LOD0/_LOD1/_LOD2`, pivot na ziemi). „Węzeł” to komórka 6×6 m jak w Martwym Lesie. **Żaden rekwizyt nie wchodzi w pas przejścia: zawsze wolne 1,6 m** (jak `CorridorLane`); belki w poprzek korytarza leżą płasko (wys. ≤ 0,35 m, da się wejść jak na `ThinLog`, bez collidera albo collider ≤ 0,35 m).

| Model | Gdzie | Ile | Collider / uwagi |
|---|---|---|---|
| `BeamLean` (3,6×2,4×2,9 m) | korytarz przy murze, stopy 1,2 m od lica, wierzchołek oparty o mur | 0,16 na węzeł prostego korytarza, tylko strona pasa | twardy tylko przy murze, pas 1,6 m wolny |
| `BeamFallen` (3,6×1,9×0,8 m) | w poprzek korytarza albo wzdłuż muru w komorze | 0,07 na węzeł; 1–2 na komorę | wys. ≤ 0,35 m nad pasem, bez blokady |
| `AshDriftSmall` (1,3×1,0×0,2 m) | przy murach, w narożnikach | 0,35 na węzeł | brak (dekoracja) |
| `AshDriftMedium` (2,2×1,7×0,34 m) | przy murach, pod belkami | 0,18 na węzeł | brak |
| `AshDriftLarge` (3,5×2,6×0,52 m) | narożniki komór, ślepe zaułki | 0,5 na komorę, 0,04 na węzeł | brak; nie na główną trasę |
| `EmberStrip` (2,45×0,13×0,80 m) | wędrująca szczelina żaru u stopy muru, skorupa popiołu na brzegach (drugie spojrzenie) | jak niżej | brak; emisja, **nie światło** |
| `EmberPile` (1,27×0,33×1,22 m) | tląca się kopczyzna popiołu, trzy odnogi pęknięć od gorącego środka | jak niżej | brak; emisja, **nie światło** |
| `EmberFissure` (1,79×0,15×1,15 m) | popękana płyta paleniska: dwie krzyżujące się szczeliny pod przechylonymi płatami skorupy | łącznie trzy warianty: 0,10 na węzeł; 2–3 na komorę (listwa 2× częściej) | brak; emisja, **nie światło** |
| `BurntCart` (3,2×1,2×1,7 m) | komory, szerokie korytarze (aleje), przy murze | 0–1 na komorę (szansa 0,35) | twardy, poza pasem |
| `BurntFurniture` (2,3×1,8×0,9 m) | komory mieszkalne, zaułki | 1 na komorę (szansa 0,5) | twardy, poza pasem |
| `ScorchedStump` (1,3×1,2×1,2 m) | korytarze i komory jak pniaki Martwego Lasu | 0,06 na węzeł | twardy mały |
| `FallenTrunkScorched` (0,9×1,4×3,6 m) | wzdłuż muru | 0,05 na węzeł | niski, do wejścia |
| `CultBrazier` (1,0×1,0×1,0 m) | komory z rytuałem Wyznawców, przy `GateFrameBurnt` | 1 na komorę kapliczną | twardy; ogień jak `Brazier` (budżet świateł), żar w misie z materiału `ember` |
| `GateFrameBurnt` (3,4×1,6×2,6 m) | wejścia do komór, ślepe zaułki, przy bramach regionu | 1–2 na region | słupy twarde po bokach, środek 1,6 m wolny |

Dekale i cząsteczki: `soot_decal_1k.png` (w `Popielisko/textures/`) na murach nad belkami i koszami, 0,3 na węzeł przy rekwizytach ogniowych; opad popiołu `falling_ash_2x2.png` (2×2, w tym samym folderze) jako cząsteczki wokół gracza, gęstość jak spadające liście Martwego Lasu.

## 5. Rozgrywka

- Od 2,5 km, Wyznawcy jak w pakiecie AF (procesje od zmierzchu, rytuały w komorach kaplicznych z `CultBrazier`).
- Ślady stóp w popiele (osobny pakiet `muse4`): grunt `M_Popielisko_AshGround`, kolor (0,62; 0,60; 0,57); ślad gracza i wrogów, trop urywa się na kamieniu bez popiołu i po deszczu.
- Żar w szczelinach nie świeci: nie jest światłem, nie wchodzi w `FireLightBudget`, nie zdradza pozycji jak flara; nocą widać go z ok. 25 m. (Poprawka muse21 po czwartej próbie gpt2: listwy były czarne, bo `PopieliskoBuilder` ustawiał flagę GI `EmissiveIsBlack`, a edytor przy zapisie zdejmuje z nią słowo kluczowe `_EMISSION` — ta sama pułapka co monolit Głębi. Jest `RealtimeEmissive`, kolor emisji `(1,8; 0,55; 0,14)` zamiast `(2,6; 0,85; 0,22)`, żeby żar był przygaszony jak tlący się popiół, nie neon. Z 2,2 m czytelny bez latarki (`look_popielisko_ember_v2_dark.png`, wiązka wyłączona); z ok. 10 m listwa leżąca płasko przy murze jest prawie niewidoczna, widać tylko błysk — obrót listew do pionu na murze dalej nie jest zrobiony.)
- Popiół tłumi kroki o ok. połowę wobec kamienia, ale ślad zostaje: ciszej, za to widać.

## 6. Czego generator jeszcze nie umie (dla integratora)

Stan po integracji (muse10, 13 grudnia 2026):

1. [x] `GroundCover.Ash` jest; osobnego `_AshCover` w `Labyrinth/Ground` nie ma — popiół grają pola liści, ale od drugiego spojrzenia na własnym materiale gruntu `M_LabyrinthGround_Ash` z proszkiem popiołu w slocie liści, więc inne krainy renderują się bez zmian, a Popielisko nie pokazuje już kształtów liści.
2. [x] Wysokość zasp popiołu z `LitterDrift` 0,22 tak jak zaspy liści Martwego Lasu, ale zaspą jest popiół (ten sam mechanizm siatki).
3. [x] Opad popiołu zamiast liści: pole atmosfery `FallingAsh` i atlas `falling_ash_2x2.png` na ścieżce spadających liści; `FallingLeaves` = 0.
4. [x] `PropKind` dla 12 modeli z §4 plus reguły `AshenDressing` wzorem `ForestDressing` (`ChamberDresser`): pas 1,6 m, belki tylko przy murze. Drugie spojrzenie dokłada `AshEmberPile` (90) i `AshEmberFissure` (91).
5. [x] Sadza na murach bez dekali: bramkowane `_SootAmount` w shaderze ścian (drugie spojrzenie) — języki sadzy od gruntu, okopcona stopa i blade wypalone plamy; dekal `soot_decal_1k.png` dalej nieużywany.

## 7. Podgląd

Bez zmian w kodzie generatora: `AgentScripts/muse3/` (skrypty podglądu), zrzuty `Screenshots/look_popielisko_preview_day.png` i `look_popielisko_preview_night.png`. Ocena w dzienniku.
