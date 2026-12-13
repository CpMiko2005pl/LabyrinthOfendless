# Głębia (glebia) — arkusz danych krainy

Najgłębsza kraina, od ok. 6 km (DESIGN 3.5): „czarny kamień ze świecącymi żyłami,
niemożliwa geometria, obce niebo; wszystkie zagrożenia naraz i anomalie”.
Kamień jest czarny i mokry, cienkie żyły świecą z jego wnętrza (zimny cyjan do
bladej zieleni, puls bardzo wolny), niebo nie jest naszym niebem.

Ten arkusz przygotował `muse6` bez zmian w kodzie generatora. Integrator dopisuje
wartości poniżej do `LandKind`, `LandProfiles`, `LandAtmospheres`, `LandMap`
i katalogu rekwizytów. Pliki zasobów już leżą w repo (rozdział „Zasoby”).

## 1. Żyły w ścianach i podłożu (punkt a) — maska, emisja i shader

### Co jest gotowe

| Plik | Zawartość |
|---|---|
| `Assets/_Project/Textures/Stone/glebia_black/T_Glebia_black_stone_veinmask_1k.png` | maska żył: białe cienkie rozgałęzione linie (1–3 px) na czerni, kafelkuje się bez szwu, żyły siedzą w pęknięciach skanu |
| `Assets/_Project/Textures/Stone/glebia_black/T_Glebia_black_stone_emissive_1k.png` | mapa emisyjna: te same żyły pokolorowane od zimnego cyjanu `(0.25, 0.85, 1.0)` do bladej zieleni `(0.55, 1.0, 0.72)`, reszta czarna |
| `Assets/_Project/Textures/Stone/glebia_black/T_Glebia_black_stone_diff_1k.png` | czarny mokry kamień (przyciemniony skan Rock064, ambientCG CC0) |
| `Assets/_Project/Textures/Stone/glebia_black/T_Glebia_black_stone_arm_1k.png` | AO / chropowatość × 0,55 (mokry połysk) / metal 0,04 |
| `Assets/_Project/Textures/Stone/glebia_black/T_Glebia_black_stone_nor_gl_1k.png` | normalna skanu Rock064 |

Kopie zestawu dla rekwizytów: `Assets/_Project/Models/Props/Glebia/textures/black_stone_*_1k.png`.

### Czy obecne parametry per kraina to uniosą? Nie.

Sprawdzone w kodzie (stan na 2026-12-12):

- `LabyrinthSurfaceOutput` (`Shaders/Include/LabyrinthCommon.hlsl`) nie ma pola emisji,
  a wspólny przebieg `LabyrinthForwardPass.hlsl` wpisuje na sztywno
  `surfaceData.emission = half3(0,0,0)`. Ani ściana, ani podłoże nie potrafią więc
  nic emitować, niezależnie od materiału.
- Shader ścian (`LabyrinthWall.shader`) nie ma żadnego slotu na mapę emisyjną ani
  parametru koloru emisji; `LandProfile.ApplyToWall` ustawia tylko istniejące
  własności (`_StoneAColor`, `_StoneBColor`, nasycenie, mech, porost, zacieki, fala).
  Nie ma więc istniejącego parametru per kraina, którym dałoby się „dowieźć” żyły.

### Najmniejsza potrzebna zmiana shadera (opis, nie wykonana)

1. `LabyrinthWallInput.hlsl` i `LabyrinthGroundInput.hlsl`: dodać do bloku
   `UnityPerMaterial` (identycznie w obu, inaczej padnie SRP Batcher):
   `half4 _VeinColor; half _VeinIntensity; half _VeinTile;` oraz jedną teksturę
   `TEXTURE2D(_VeinEmissive)` próbkowaną istniejącym samplerem ścian/podłoża.
   Do tego jedna zmienna globalna `half _VeinPulse` (jak `_LabyrinthWetness`),
   ustawiana raz na klatkę z `WorldWetness`-podobnego miejsca:
   `_VeinPulse = 0.78 + 0.22 * sin(2π * t / 7 s)`, czyli puls o okresie ok. 7 s.
2. `LabyrinthCommon.hlsl`: dodać `half3 emission;` do `LabyrinthSurfaceOutput`.
3. `LabyrinthWallSurface.hlsl` (i odpowiednik w podłożu, próbka z projekcji XZ):
   po policzeniu `albedo` i maski mchu:
   `emission = SAMPLE_TEXTURE2D(_VeinEmissive, sampler, uv / _VeinTile).rgb
   * _VeinColor.rgb * (_VeinIntensity * _VeinPulse) * (1.0 - moss);`
   Żyły nie rosną na mchu; mech Głębi jest i tak prawie zerowy.
4. `LabyrinthForwardPass.hlsl`: jedna linia —
   `surfaceData.emission = surface.emission;` zamiast zera.
5. `LandProfile`: dwa nowe pola z domyślnymi zerami (`VeinIntensity = 0`,
   `VeinColor`), ustawiane w `ApplyToWall`/`ApplyToGround` tylko gdy
   `material.HasProperty("_VeinIntensity")` — wzorem istniejącego `_TideHeight`.
   Dla Głębi: `_VeinTile = 3.0` (jak `_StoneATile`), `_VeinColor = (0.55, 1.5, 1.7)`
   (HDR, żeby bloom złapał tylko najjaśniejsze odcinki), `_VeinIntensity = 1.35`.

Koszt: jedna dodatkowa próbka tekstury na piksel ściany i podłoża, zero świateł
(żyły świecą, ale nie oświetlają — zgodnie z zamówieniem). Ryzyko: tylko
zgodność bloków `UnityPerMaterial` między przebiegami; test `LandTests` i zrzut
nocny wystarczą. Do czasu tej zmiany żyły widać na rekwizytach (materiał
`M_Glebia_VeinStone`, standardowa emisja URP Lit) i w renderach Blendera.

Wykonanie (muse13): zmiana zrobiona jak wyżej, z dwiema różnicami. Puls nie ma
osobnej zmiennej globalnej: `LabyrinthCommon.hlsl` liczy go z `_Time.y`
(`LabyrinthVeinPulse`, okres ok. 7 s). Próbka mapy żył jest tylko przy
`_VeinIntensity > 0`, więc inne krainy nie płacą nawet odczytami i renderują
się dokładnie jak wcześniej (test `GlebiaTests.TheVeins_GlowOnlyInGlebia`).
Liczby po zrzutach: przy kafelku 3 m i sile 1,35 żyły pokrywały każdy mur gęstą
neonową siecią w dzień i w nocy, więc w profilu jest `_VeinTile = 8`
i `_VeinIntensity = 0,8` (kolor bez zmian). Teksturę podpina
`WorldMaterialBuilder` na wszystkie materiały ścian i podłoża.

Korekta muse21 po czwartej próbie gpt2: przy 8 m i 0,8 nocny mur nadal czytał
się jak ściana esów (ten sam wzór na obu ścianach i posadzce), a dzień jak noc.
Dwie rundy liczb: runda 1 (`_VeinTile = 16`, `0,5`, światło 1,35) tylko
pogrubiła żyły (próbka `uv / _VeinTile` skaluje szerokość linii z kafelkiem),
więc runda 2 poszła w drugą stronę: `_VeinTile = 5`, `_VeinIntensity = 0,30`
(kolor bez zmian) — nocą zostają nad czarnym kamieniem tylko najjaśniejsze
rdzenie żył (pokrycie mapy powyżej 60/255 to ok. 3%), dzień: `LightIntensity`
atmosfery 2,0 i `FogTint (0,88; 0,93; 1,00)`. Pomiar na tym samym stanowisku
co para `look_glebia_{day,night}.png`: mur dzienny 36,7 → 49,1 średniej
luminancji, cała klatka 34,4 → 37,9 (górny pas to czarne obce niebo,
poza tymi liczbami), nocny mur 16,6 → 16,2 przy wyraźnie cieńszych żyłach.
Zrzuty: `look_glebia_day_v2.png`, `look_glebia_night_v2.png`.

## 2. Pola krainy — wartości do wpisania

### `LandKind` i `LandMap` (integrator)

- Nowa wartość enuma: `Glebia` (po `HunterQuarter`; nie zmieniać kolejności istniejących).
- Nazwa: „Głębia”. Reguła mapy: regiony od głębokości 6 km w stronę Latarni;
  poniżej 6 km Głębia nie występuje. Wszystkie zagrożenia naraz: mnożniki miejsc
  wrogów jak niżej, anomalie dozwolone (to kraina anomalii, por. `glebia-geometria.md`).

Uwaga integratora (muse13): arkusz powstał przed wpięciem Popieliska (muse10)
i Bladych Murów (muse11). Enum dopisany na końcu (po `BladeMury`, kolejność
istniejących bez zmian), `Count = 7`. Rząd regionu to 384 m, więc 6 km wypada
na rząd 16: rzędy do 15 zostają dokładnie jak u muse11 (hasze regresji),
a od rzędu 16 Głębia bierze 55% regionów, reszta dzieli się po równo między
cztery głębokie krainy (Blade Mury, Popielisko, Dzielnica Łowców, Martwy Las).
Dwie liczby profilu zmieniły się po zrzutach dziennych: `StoneTint` z arkusza
mnoży bazowy kolor skanu (ok. 0,47), więc dzień czytał się jak noc — w grze
jest `(0,42, 0,48, 0,60)`, a `LightIntensity` atmosfery 0,95 zamiast 0,72;
dzień jest teraz przygaszony i obcy, ale czytelny jako dzień. (muse21: 0,95
dalej czytało się jak noc w korytarzu — czwarta próba gpt2 — więc po dwóch
rundach jest 2,0 przy `FogTint (0,88; 0,93; 1,00)`; pomiar muru 36,7 → 49,1,
patrz dopisek w rozdz. 1. `StoneTint` bez zmian.)

### `LandProfile` (nowy wpis `Glebia`, wzór pól z `LandProfiles.cs`)

| Pole | Wartość | Uwaga |
|---|---|---|
| `StoneTint` | `(0.20, 0.23, 0.29, 1)` | czarny, zimny kamień |
| `StoneSaturation` | `0.05` | prawie bezbarwny skan |
| `StainColor` | `(0.07, 0.10, 0.14, 1)` | zimny film zamiast zieleni |
| `MossAmount` | `0.05` | mechu prawie nie ma |
| `MossTopReach` | `0.30` | |
| `WetBase` | `1.80` | kamień mokry wysoko od podłoża |
| `MossColor` | `(0.05, 0.08, 0.07, 1)` | |
| `LichenColor` | `(0.30, 0.38, 0.40, 1)` | blady, sinawy porost |
| `LichenAmount` | `0.06` | |
| `StreakAmount` | `0.35` | krótkie zacieki |
| `TideHeight` | `0` | brak pasa glonów |
| `UsesDryGround` | `false` | podłoże bazowe, nie suche |
| `MudAmount` | `0.15` | |
| `PuddleLevel` | `0.60` | częste czarne kałuże w płytach |
| `LeavesAtWalls` | `0` | brak liści |
| `LeavesScatter` | `0` | |
| `LeavesCover` | `0` | |
| `DirtAmount` | `0.25` | |
| `DirtColor` | `(0.030, 0.035, 0.042, 1)` | prawie czarna ziemia |
| `JointMoss` | `0.02` | |
| `SoilMoss` | `0` | |
| `SoilEdge` | `0.6` | |
| `LitterDrift` | `0` | |
| `Underfoot` | `GroundCover.Paving` | kroki po czarnym bruku |
| `SunkTint` | `(0.010, 0.012, 0.014, 1)` | |
| `FloodShare` | `0` | brak zalania regionów; kałuże to rekwizyty |
| `GrassAmount` | `0` | nic nie rośnie |
| `FernAmount` | `0` | |
| `IvyThresholdShift` | `0.50` | bluszcz praktycznie znika |
| `IvyLeafShare` | `0` | |
| `ReedRate` | `0` | |
| `FoliageDryness` | `1.0` | gdyby coś zostało, jest martwe |
| `Forest` | `null` | brak drzew |
| `EnemySpotScale` | `1.8` | wszystkie zagrożenia naraz |
| `GreatTreeScale` | `0` | sylwetkę robią unoszące się fragmenty |

### `LandAtmosphere` (nowy wpis `Glebia`, wzór pól z `LandAtmospheres.cs`)

| Pole | Wartość | Uwaga |
|---|---|---|
| `FogScale` | `3.4` | widoczność ok. 25–40 m w dzień |
| `FogResponse` | `0.70` | |
| `GroundFogShare` | `0.50` | |
| `FogTint` | `(0.62, 0.72, 0.85, 1)` | zimna, niebieskawa mgła |
| `FogGroundShade` | `0.35` | |
| `LightTint` | `(0.82, 0.88, 1.00, 1)` | obce, zimne światło |
| `LightIntensity` | `0.72` | |
| `Weather` | `(2.2, 0.5, 1.6, 0.4, 0.25, 0.9)` | pochmurno i mgła, rzadki deszcz, czasem burza |
| `WindScale` | `0.60` | powietrze prawie stoi |
| `WetnessScale` | `1.20` | kamień zawsze mokry |
| `FallingLeaves` | `0` | |
| `Dryness` | `0` | |
| `NightLift` | `0.05` | noc zostaje ciemna; świecą tylko żyły |
| `NightTint` | `(0.45, 0.75, 0.85, 1)` | sinawy odcień nocy, w kolorze żył |

### Niebo (punkt g)

- Gotowy plik: `Assets/_Project/Textures/World/T_GlebiaSky_2k.png`
  (equirect 2048×1024) i materiał `Assets/_Project/Materials/World/M_Glebia_Sky.mat`
  (Skybox/Panoramic, ekspozycja 0,85).
- Na niebie: gwiazdy ułożone w dokładną spiralę i w regularną siatkę 9×4,
  kilkanaście zbyt dużych czerwonych gwiazd oraz drugi księżyc — duży (ok. 7°
  średnicy), przygaszony, bladozielonkawy, nisko nad horyzontem; nasz mały
  księżyc jest obecny dla kontrastu.
- Obecne niebo gry jest proceduralne (`Labyrinth/Sky`) i nie ma slotu na teksturę.
  Najmniejsze podpięcie: przy `LandChanged` na Głębię podmienić
  `RenderSettings.skybox` na `M_Glebia_Sky` (twarda podmiana na bramie; mgła,
  światło i tak przechodzą przez `LandFade` w 20 s). Alternatywa droższa:
  slot tekstury w `LabyrinthSky.hlsl`. Rekomendacja: podmiana skyboxa.

## 3. Rekwizyty i wystrój

Modele: `Assets/_Project/Models/Props/Glebia/*.fbx`, każdy z `LOD0/LOD1/LOD2`
w jednym pliku, pivot na gruncie (wyjątek: `FloatingCluster`), UV bez nakładek.
Skrypt: `Tools/blender/props/glebia.py`. Proponowane nowe `PropKind`
(integrator dopisuje po `57`, przed `RubbleBlock = 64`): `GlebiaShardSmall = 58`,
`GlebiaShard = 59`, `GlebiaSpikeCluster = 60`, `GlebiaMonolith = 61`,
`GlebiaFloating = 62`, `GlebiaArch = 63` oraz `GlebiaPool = 67` (po
`RubbleDrum = 66`; `64` jest zajęte przez `RubbleBlock`).

Wymiary zmierzone w Unity po imporcie (LOD0, pivot na gruncie):

| Rekwizyt | Rozmiar (szer. × wys. × gł.) | Gdzie i ile | Kolizja |
|---|---|---|---|
| (b) `ShardSmall` | 0,32 × 0,64 × 0,30 m | przy stopie murów, grupki 2–5 co 6–10 m korytarza; w komorach 4–8 przy ścianach | brak (dekoracja) |
| (b) `Shard` | 0,64 × 1,51 × 0,56 m | pojedynczo co 12–20 m korytarza, zawsze przy murze; 1–3 na komorę | tak, kapsuła przy podstawie, nie wchodzi w pas ruchu |
| (b) `SpikeCluster` | 1,92 × 3,02 × 1,26 m | narożniki komór 0–1 (ok. 40% komór), ślepe zaułki ok. 25%, nigdy w korytarzu | tak, tylko środkowy kolec; zostawia pas 1,5 m |
| (c) `Monolith` | 0,98 × 3,25 × 0,38 m | komory ok. 15%, zawsze przy murze, frontem do środka; przy bramach ok. 10% | tak, pełna |
| (d) `FloatingCluster` | 3,95 × 1,83 × 2,81 m, pivot w środku | nad szczytami murów: 0–2 na region, wysokość pivota = szczyt muru + 1,2…2,5 m, obrót losowy z ziarna; statyczny | brak (poza zasięgiem) |
| (e) `CrackedArch` | 3,64 × 3,51 × 0,55 m, prześwit ok. 2,4 m | ślepe zaułki i ściany komór ok. 20%, ustawiony przy murze albo wolno stojący „donikąd”; nigdy na trasie | tak, filary |
| (f) `BlackPool` | 3,77 × 0,38 × 3,50 m (dysk Ø 3,4 m) | komory ok. 25%, zagłębienia korytarzy ok. 10%; materiał `M_Glebia_BlackWater` | brak; woda płytka, nie spowalnia |

Zasada wspólna: nic twardego nie wchodzi w pas 1,5 m środka korytarza ani
w prześwit bramy; odłamki w korytarzu stoją tylko przy stopie muru po jednej stronie.

Uwagi integratora (muse13): numery `PropKind` to 83–89 (58–69 zajęło Popielisko,
70–79 Blade Mury, 80–82 gruz i drzewo po przenumerowaniu muse11). Stawki odłamków
w korytarzach wzięte dosłownie z tabeli dawały ok. 8 tys. małych odłamków
i 10 tys. rekwizytów na region (pomiar; inne głębokie krainy mają 4,2–4,4 tys.),
więc w `ChamberDresser.Glebia.cs` grupy małych odłamków stoją co ok. 30 m,
a duży odłamek co ok. 30 m; region ma wtedy 3,9–4,4 tys. rekwizytów. Monolitów
przy bramach nie ma: węzły bram i sąsiednie są wolne we wszystkich krainach,
więc te 10% przeszło do komór. Łuk ma jeden prostopadłościenny kolider zamiast
dwóch filarowych (tyle umie system rekwizytów) i stoi tylko plecami do muru.

### Czarne kałuże (punkt f) — materiał

`Assets/_Project/Materials/World/M_Glebia_BlackWater.mat` (shader `Labyrinth/Water`):
`_DeepColor (0.004, 0.005, 0.006)`, `_ShallowColor (0.010, 0.013, 0.014)`,
`_Absorption 24`, `_Opacity 0.995`, `_RippleStrength 0.03` (woda stoi),
`_ReflectionStrength 0.35`, `_SpecularStrength 0.8`, `_SkyOcclusionFloor 0.06`,
rzęsa i liście `0`, kręgi deszczu `0.15`. Odbija prawie tylko niebo i żyły;
to nie jest woda Mokradeł — nie ma dna, roślin ani brzegu.

## 4. Rozgrywka (z tabeli DESIGN 3.5)

- Wszystkie zagrożenia naraz: Zagubieni, Łowcy, Wyznawcy i Ono bez ograniczeń
  krainy; `EnemySpotScale 1.8`.
- Anomalie: to jedyna kraina, w której anomalie są regułą, nie wyjątkiem —
  mechanizmy w `docs/krainy/glebia-geometria.md`.
- Brak roślinności i ogniskowych punktów orientacyjnych: orientacja po żyłach,
  monolitach i unoszących się fragmentach (widać je ponad murami).
- Dźwięk tła (propozycja dla właściciela audio): cisza jak w anomalii, bez wiatru;
  nie jest częścią tego pakietu.

## 5. Czego generator jeszcze nie umie (dla integratora)

1. Emisja ścian/podłoża — zmiana shadera z rozdziału 1 (ok. 15 linii HLSL + 2 pola profilu).
2. `PropKind`, wpisy `PropCatalog` i źródła w `PropSetBuilder` dla 7 rekwizytów
   oraz reguły w dresserze (tabela wyżej); `M_Glebia_VeinStone` na monolit,
   `M_Glebia_BlackStone` na resztę, `M_Glebia_BlackWater` na kałuże.
3. Podmiana nieba na `M_Glebia_Sky` przy wejściu do krainy.
4. `FloatingCluster` potrzebuje reguły wysokości (szczyt muru + offset),
   zwykły dresser stawia wszystko na gruncie.
