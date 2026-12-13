# Blade Mury — arkusz danych krainy

Kraina z tabeli w `DESIGN.md` rozdz. 3.5: od ok. 4 km, „biały kamień, kości, blade kwiaty,
cisza", teren Onego (wysoka zakryta postać, która stoi i patrzy). Nastrój: ossuarium pod
zachmurzonym niebem, wybielone i ciche, piękne i złe. Prawie bez koloru, bez mchu i bez wiatru.

Ten arkusz daje integratorowi gotowe liczby. Nie ma jeszcze: wartości w `LandKind`
(integrator dodaje `BladeMury`), wpisu w `LandProfiles`/`LandAtmospheres`, `PropKind`,
`PropCatalog`, `PropSet` ani reguł w `ChamberDresser`. Modele i materiały są gotowe
(krok 1 niżej), a liczby do profili są w krokach 2 i 3.

**Stan po integracji (muse11): kraina jest wpięta w generator** — `LandKind.BladeMury`
od wiersza 11, profile i atmosfera z kroków 2–3 (z korektami tintu muru i porostu,
uwagi przy tabelach), 10 rekwizytów przez `ChamberDresser.BladeMury.cs` z pasem
1,6 m, testy `BladeMuryTests` z haszami regresji wierszy 7–10. Zostaje cisza
w warstwie dźwięku (prośba do gpt1 na tablicy i w `docs/styk.md` „Krainy" pkt 9).

**Drugie spojrzenie (muse27):** na zrzutach v2 mur w dzień był tak samo średnioszary
jak wszędzie, panel ossuaryjny płaski, zaspa jak papierowa elipsa, a kwiatów prawie
nie było widać. Poprawki: tint muru (1,75; 1,63; 1,47) o iloczynie z czystą bazą
ok. (0,82; 0,80; 0,75), mech dokładnie 0, jaśniejsze zachmurzone światło 1,02;
panel przebudowany na trzy warianty z niszami głębokimi na 0,37 m (`PropKind` 73,
90 i 91, w wariancie C cały szkielet z `Generated/remains`); zaspy z nakładających się
płatów w teksturze `chalkdust` (skan rozmyty, bez spoin); kwiaty wyższe i gęstsze,
z czaszką u podstawy każdej kępy i dużo liczniejsze w wystroju. Zrzuty:
`look_blade_mury_v3_day.png`, `_v3_night.png`, `_v3_prop.png`.

## 1. Zasoby (gotowe)

Skrypt: `Tools/blender/props/blade_mury.py` (Blender 5.1, `-b -P ... -- [preview|Nazwa]`;
bez argumentów eksportuje wszystko, `preview` renderuje obrazy kontrolne Cycles).
Modele: `Assets/_Project/Models/Props/BladeMury/*.fbx`, w każdym obiekty
`<Nazwa>_LOD0`, `<Nazwa>_LOD1`, `<Nazwa>_LOD2`. Pivot na ziemi pośrodku (panel, stela
i tkaniny: tył równo z osią +Y modelu, przód w −Y Blendera = +Z Unity), skala 1.
Budowa materiałów i importu: menu `Tools/Labyrinth/Build Blade Mury Models`
(`Assets/_Project/Editor/Props/BladeMuryBuilder.cs`) — tworzy `M_Prop_BM_white_stone`,
`M_Prop_BM_chalk`, `M_Prop_BM_pale_cloth`, `M_Prop_BM_flower` i podpina istniejący
`M_Prop_bone`; `PropSet.asset` nie jest ruszany.

| Model (proponowany PropKind) | Rozmiar ok. (szer. × wys. × gł.) | Trójkąty LOD0/1/2 ok. | Materiał |
|---|---|---|---|
| `BladeBonePileSmall` (`BonePileSmall.fbx`) | 0,9 × 0,2 × 0,6 m | 3000 / 1650 / 700 | bone |
| `BladeBonePileMedium` (`BonePileMedium.fbx`) | 1,4 × 0,25 × 1,3 m | 5900 / — / — | bone |
| `BladeBonePileLarge` (`BonePileLarge.fbx`) | 2,2 × 0,35 × 2,0 m | 9000 / — / — | bone |
| `BladeOssuaryPanel` (`OssuaryPanel.fbx`) | 2,46 × 2,37 × 0,84 m* | 13400 / 7100 / 3900 | white_stone + bone |
| `BladeOssuaryPanelB` (`OssuaryPanelB.fbx`) | 2,47 × 2,37 × 0,83 m* | 10400 / 5900 / 3300 | white_stone + bone |
| `BladeOssuaryPanelC` (`OssuaryPanelC.fbx`) | 2,47 × 2,36 × 0,67 m* | 15300 / 8600 / 4300 | white_stone + bone + remains_skeleton |
| `BladePaleFlowers` (`PaleFlowers.fbx`) | 0,78 × 0,95 × 0,55 m | 1700 / 960 / 510 | pale_cloth (łodygi) + flower (karty) + bone |
| `BladeSarcophagusClosed` (`SarcophagusClosed.fbx`) | 2,35 × 1,15 × 1,1 m | 90 / 90 / 90 | white_stone |
| `BladeSarcophagusOpen` (`SarcophagusOpen.fbx`) | 2,9 × 1,05 × 2,2 m (z wiekiem na ziemi) | 160 / 160 / 160 | white_stone + chalk |
| `BladeShrineStele` (`ShrineStele.fbx`) | 1,15 × 2,05 × 0,55 m | 3500 / 1200 / 420 | white_stone + chalk (płaskorzeźba) |
| `BladeDustDrift` (`DustDrift.fbx`) | 2,39 × 0,18 × 1,29 m | 1400 / 490 / 170 | chalkdust |

\* Głębokość paneli liczona do czaszki wypadłej u stopy; sama rama ma 0,42 m,
a nisze 0,37 m głębokości za jej licem (muse27).
| `BladeClothStrips` (`ClothStrips.fbx`) | 1,5 × 2,0 × 0,3 m | 120 / 90 / 60 | white_stone (belka) + pale_cloth |

Kości w kopcach i czaszki w panelu to te same części co istniejące
`Models/Props/bones/` i `Models/Props/skull/` (skrypty `bones.py`, `skull.py`),
przestawione i zdecymowane w `blade_mury.py`. Karty kwiatów: jedna roślina na karcie
0,17 × 0,30 m, dwie karty na krzyż na roślinę, test alfa 0,32, dwustronne; tekstura
`textures/flower_diff_1k.png` ze zdjęcia okazu `textures/flower_source.png`
(wygenerowane w tej sesji generatorem obrazów, tło zamienione na alfę w skrypcie).
Tekstury kamienia i kredy: ten sam skan CC0 co mur główny, wybielony w skrypcie
(1K, `white_stone_*`, `chalk_*`). Tkanina: skan lnu CC0 z Dzielnicy Łowców.
Szczegóły i licencje: `ASSETS.md`, hasło „Blade Mury”.

Wady znane z obrazów kontrolnych Blendera (`AgentScripts/muse5/previews/`):
karty kwiatów w podglądzie Cycles wychodzą niebieskawe (materiał podglądu bez
prawidłowego cięcia alfy; w Unity karta używa URP Lit z AlphaClip i wygląda jak
okaz ze zdjęcia), zaspa kredowa nosi wzór spoin skanu kamienia (w grze przygaszony
nasyceniem 0,07 i tintą 0,72), płaskorzeźba na steli jest płytka i czyta się
głównie sylwetką.

## 2. `LandProfile` (do wpisania w `Scripts/Maze/Lands/LandProfiles.cs`)

Nowy wpis `BladeMury = new LandProfile(LandKind.BladeMury)`; pola jak Martwy Las,
wartości:

| Pole | Wartość | Uwaga |
|---|---|---|
| `FloodShare` | 0 | brak wody stojącej |
| `FloodNoiseScale` | 34 (domyślna) | nieużywane |
| `FloodDepth` | 0,3 (domyślna) | nieużywane |
| `WaterSurface` | −0,04 (domyślna) | nieużywane |
| `IslandChance` | 0 | |
| `ChamberReeds` | 1 (domyślna) | brak trzcin, bo brak wody |
| `StoneTint` | (1,55; 1,52; 1,46) | bielszy i jaśniejszy niż Martwy Las (1,42; 1,30; 1,14) |

Uwaga integratora (muse11): w grze 1,55 czytało się ciemnobrązowo, bo
`StoneTint` mnoży ciemną, ciepłą bazę skanu muru (ok. (0,17; 0,14; 0,11)),
a podgląd z kroku 9 podmieniał kolor wprost. Wpisana ówcześnie wartość to
(3,1; 3,8; 5,0): kanały przeskalowane przeciw bazie, żeby mur wyszedł
neutralnie blady o jasności z arkusza, a nie w proporcji z arkusza.

Uwaga (muse17): kalibracja muse11 wisiała na wspólnym materiale zanieczyszczonym
przez stare skrypty podglądu (baza ok. 0,17), a muse13 odtworzył materiały muru
i podłoża z sankcjonowanego buildera do wartości HEAD, więc baza skanu to dziś
czyste (0,47; 0,49; 0,51) i ten sam tint dawał wypłukany lodowy błękit. Wpisana
wartość to teraz (1,12; 1,09; 1,08) — ten sam iloczyn z bazą (ok.
(0,53; 0,53; 0,55)) co u muse11, czyli neutralny blady kamień; luminancja
w kadrach kontrolnych: dzień 152,7 (HEAD przed korektą) → 69,5 wobec 70,2
zaakceptowanego, noc 34,7 wobec 35,6. Materiałów
rekwizytów (`BladeMuryBuilder`) nie ruszano, bo liczby nocne tego nie wymagały.

Uwaga (muse27, drugie spojrzenie): koordynator odrzucił ten poziom — w dzień mur
nie różnił się od innych krain. Wpisana wartość to (1,75; 1,63; 1,47): iloczyn
z czystą bazą ok. (0,82; 0,80; 0,75), lica kredowe, a spoiny i ciemne plamy skanu
zostają ciemniejsze o tę samą proporcję. Ciepła kolejność kanałów pilnuje, żeby
nie wyszedł śnieg ani niebieski lód. Razem z tym: `MossAmount` 0,02 → 0 (koniec
ciemnych plam mchu), `WetBase` 0,30 → 0,15, `LichenAmount` 0,55 → 0,45,
`StreakAmount` 0,45 → 0,55 (szare zacieki zostają), pył w posadzce jaśniejszy
i grubszy (`DirtAmount` 0,70, `DirtColor` (0,76; 0,74; 0,68), `JointMoss` 0),
światło atmosfery 0,78 → 1,02 o tinta (1,00; 0,98; 0,94), nocna (0,60; 0,63; 0,68).
Luminancja kadrów v3: nie zmierzona — praca przerwana pauzą autora przed sesjami
Play; następca mierzy na zrzutach v3 i dopisuje tu liczby.
| `StoneSaturation` | 0 | kamień bez własnego koloru skanu |
| `StainColor` | (0,96; 0,95; 0,92; 1) | prawie biały nalot pyłu, nie zielony film |
| `MossAmount` | 0,02 | praktycznie bez mchu |
| `MossTopReach` | 0,25 | |
| `WetBase` | 0,30 | sucha stopa muru |
| `TideHeight` | 0 | brak pasa glonów |
| `TideColor` | domyślny, nieużywany | |
| `MossColor` | (0,45; 0,44; 0,40; 1) | szary, gdyby mech jednak się pojawił |
| `LichenColor` | (0,82; 0,81; 0,76; 1) | blada skorupa, nie kolor |

Uwaga integratora (muse11): w grze porost wychodził oliwkowy, bo shader muru
barwi go ku (0,95; 1; 0,84) ze zmiennym czynnikiem makro — jak w Popielisku
u muse10. Wpisany kolor to (0,84; 0,81; 0,83), skompensowany w połowie
(pełna kompensata czytała się lawendowo tam, gdzie czynnik jest mały).
| `LichenAmount` | 0,55 | |
| `MossSaturation` | 0 | |
| `StreakAmount` | 0,45 | mniej zacieków niż w Martwym Lesie (0,65) |
| `UsesDryGround` | false | posadzka to blady bruk z pyłem kostnym, nie ściółka |
| `MudAmount` | 0,04 | |
| `PuddleLevel` | 0,05 | kałuże prawie nigdy |
| `LeavesAtWalls` | 0 | |
| `LeavesScatter` | 0 | |
| `LeavesCover` | 0 | |
| `DirtAmount` | 0,55 | pył między płytami |
| `LeavesColor` | (0, 0, 0, 0) domyślny, nieużywany | |
| `LeavesSaturation` | −1 (domyślna) | |
| `DirtColor` | (0,62; 0,60; 0,56; 1) | pył kostny |
| `JointMoss` | 0,02 | |
| `SoilMoss` | 0 | |
| `SoilEdge` | 0,7 | |
| `LitterDrift` | 0,05 | niskie zaspy pyłu przy murach (ten sam mechanizm co liście) |
| `Underfoot` | `GroundCover.Paving` | krok cichy na kredzie należy do warstwy dźwięku, nie do nowego typu podłoża |
| `SunkTint` | (0, 0, 0, 0) domyślny | brak cystern z wodą do barwienia |
| `ShoreStones` | 0 | |
| `WaterLineBand` | 0,12 (domyślna), nieużywane | |
| `WaterDeep`, `WaterShallow`, `WaterAbsorption`, `WaterOpacity`, `WaterRipples`, `WaterReflection`, `WaterGlint`, `WaterSkyOcclusion`, `WaterRippleTile`, `WaterWallColor`, `WaterShoreLine`, `WaterDuckweed`, `WaterLeaves` | wartości domyślne klasy | kraina bez wody; cysterny komorowe biorą wodę globalną jak w Martwym Lesie |
| `GrassAmount` | 0,06 | pojedyncza sucha kępka, nie łąka; kwiaty są rekwizytami |
| `IvyThresholdShift` | 0,55 | bluszczu prawie nie ma |
| `ReedRate` | 0 | |
| `FernAmount` | 0 | |
| `IvyLeafShare` | 0,05 | same suche pędy |
| `IvyStemScale` | 1,2 | |
| `FoliageDryness` | 0,85 | |
| `FoliageDryColor` | (0,68; 0,66; 0,60) | wybielona, nie brązowa |
| `Forest` | null | brak drzew |
| `EnemySpotScale` | 0,5 | pusto; to teren Onego, nie zwykłych wrogów |
| `GreatTreeScale` | 0 | brak wielkich drzew na horyzoncie |

Do tego w `LandProfiles.Of` dodać `case LandKind.BladeMury: return BladeMury;`.

## 3. `LandAtmosphere` (do wpisania w `Scripts/Environment/LandAtmospheres.cs`)

| Pole | Wartość | Uwaga |
|---|---|---|
| `FogScale` | 3,4 | w dzień widać ok. 35–60 m, dalej biel |
| `FogResponse` | 0,7 | |
| `GroundFogShare` | 0,45 | cienka mgła przy ziemi, nie mur |
| `FogTint` | (0,97; 0,97; 0,96) | prawie biała |
| `FogGroundShade` | 0,08 | grunt mało ciemniejszy od horyzontu |
| `LightTint` | (0,96; 0,97; 1,00) | zimne, zachmurzone |
| `LightIntensity` | 0,78 | płaskie światło spod chmur |
| `Weather` | `new WeatherBias(3,0; 0,7; 1,2; 0,15; 0,08; 0,05)` | kolejność: pochmurno, przejaśnienie, mgła, mżawka, deszcz, burza; prawie zawsze pochmurno, deszcz i burza prawie nigdy |
| `WindScale` | 0,12 | bezwietrznie; pasy tkaniny i kwiaty stoją nieruchomo |
| `WetnessScale` | 0,25 | kamień mało ciemnieje |
| `FallingLeaves` | 0 | nic nie opada |
| `Dryness` | 0,7 | suchy nalot na rekwizytach |
| `NightLift` | 0,22 | noc blada, mury jaśniejsze od ziemi |
| `NightTint` | (0,62; 0,66; 0,74; 1) | zimna biel nocy; sylwetka Onego odcina się od nieba |

Do tego w `LandAtmospheres.Of` dodać `case LandKind.BladeMury: return BladeMury;`.

Niebo i obraz końcowy: bez osobnego profilu Volume na krainę (system ich nie ma);
wystarcza mgła i światło wyżej. Latarnia zostaje widoczna jak wszędzie.

## 4. Gdzie kraina występuje (do wpisania w `LandMap`)

Region ma 384 m, więc 4 km to rząd 11 (4224 m). Propozycja do `LandMap.Of`:
rzędy 0–3 bez zmian, rzędy 4–6 (Dzielnica Łowców) bez zmian, rzędy 7–10 mieszanka
jak dziś („dalej wszystkie wymieszane", po dodaniu piątej krainy `Count = 5`),
od rzędu 11: Blade Mury z prawdopodobieństwem 0,55 na region, reszta losowana
jak dziś spośród pozostałych. `LandMap.DisplayName`: „Blade Mury".
Głębokość startu krainy w komunikacie krainy: pierwszy region z rzędu ≥ 11.

Uwaga integratora (muse11): arkusz powstał przed wpięciem Popieliska przez muse10.
Popielisko zajęło rzędy 7–9, a rząd 10 miesza trzy głębokie krainy po równo; te
rzędy zostają bez zmian (hasze regresji). Blade Mury są więc szóstą krainą
(`Count = 6`), a od rzędu 11 reszta po 0,55 dzieli się po równo między te trzy
głębokie krainy (po 0,15), nie między wszystkie płytsze.

## 5. Wystrój: co gdzie i ile

Zasada wspólna: nic twardego nie blokuje przejścia. W korytarzu zostaje wolny pas
1,6 m pośrodku; rekwizyty twarde stoją przy stopie muru albo w niszy w murze.
Sarkofagi i stela tylko w komorach i ślepych zaułkach, nigdy na głównej trasie
ani przy bramach, starcie, łupie, kryjówkach i miejscach wrogów.

Na węzeł korytarza (6 × 6 m), losowanie niezależne, przy stopie muru:

| Rekwizyt | Szansa / węzeł | Położenie |
|---|---|---|
| `BladeBonePileSmall` | 0,35 | przy murze, obrót dowolny |
| `BladeBonePileMedium` | 0,12 | przy murze; nie w węźle z małym kopcem |
| `BladePaleFlowers` | 0,18 | przy murze albo przy kopcu kości w tym węźle |
| `BladeDustDrift` | 0,22 | przy murze, wydłużona wzdłuż korytarza |
| `BladeOssuaryPanel` | 0,10 | na licu muru, tył w murze (głębokość modelu 0,36 m, z tego 0,20 m w murze), dół na posadzce |
| `BladeClothStrips` | 0,06 | belka na licu muru na 1,92 m, pasy wiszą do ok. 0,65 m; nigdy nad przejściem węższym niż 4 m |

Na komorę, dodatkowo do reguł korytarzowych w jej węzłach:

| Rekwizyt | Liczba / komorę | Położenie |
|---|---|---|
| `BladeBonePileLarge` | 0–2 (szansa 0,5 na każdy z dwóch rzutów) | przy murze komory, min. 3 m od wejść |
| `BladeBonePileMedium` | 1–3 | przy murze albo przy dużym kopcu |
| `BladePaleFlowers` | 4–8 kęp | przy murach, przy kościach i w szczelinach posadzki |
| `BladeDustDrift` | 2–4 | przy murach i w narożnikach |
| `BladeOssuaryPanel` | 1–3 | na murach komory, min. 2,5 m od wejść |
| `BladeSarcophagusClosed` | 0–1 (szansa 0,35) | przy murze, długa oś równolegle do muru |
| `BladeSarcophagusOpen` | 0–1 (szansa 0,25; nie razem z zamkniętym w tej samej komorze) | jak wyżej; wieko na ziemi przed sarkofagiem jest częścią modelu |
| `BladeShrineStele` | 0–1 (szansa 0,30) | przy murze albo wolno stojąca w komorze typu cmentarzysko; przodem do środka komory |
| `BladeClothStrips` | 0–2 | na murach komory |

Ślepy zaułek: `BladeBonePileMedium` albo `Large` z szansą 0,6, do tego
`BladePaleFlowers` 0–2 kępy. Komora typu cmentarzysko (DESIGN 3.2) w tej krainie:
zawsze 1 sarkofag (zamknięty albo otwarty po połowie), 2–4 panele ossuaryjne
i 1 stela z szansą 0,7.

Uwaga integratora (muse11): generator nie ma jeszcze rodzaju komory
„cmentarzysko" (`ChamberKind` kończy się na `Anomaly`), więc to wzmocnienie
nie jest wpięte; sarkofagi, panele i stela wypadają z ogólnych reguł komorowych
wyżej. Do podpięcia, gdy taki rodzaj komory powstanie.

Kolizje (do `PropCatalog`): kopce kości, kwiaty, zaspy i pasy tkaniny bez kolizji
(`Solid = false`, jak `BonesPile`); panel bez kolizji (stoi w murze, kolizję daje mur);
sarkofagi `Solid = true`, `ColliderShrink = (0,92; 1)`; stela `Solid = true`,
`ColliderShrink = (0,85; 1)`. Szkielet w kopcu dużym nie jest osobnym rekwizytem.

## 6. Pogoda, pora dnia i dźwięk

Pogoda: prawie stałe zachmurzenie (krok 3); mgła własna krainy, nie pogodowa,
utrzymuje widoczność 35–60 m także w „przejaśnieniu". Wiatr 0,12: trawy i pędy
prawie się nie ruszają, pasy tkaniny wiszą nieruchomo (geometria zamrożona w modelu,
bez osobnej animacji). Deszcz prawie nigdy; gdy spadnie, pył kredowy ciemnieje
jak kamień (`WetnessScale` 0,25) i krok robi się jeszcze cichszy.

Dźwięk (nie należy do tego zadania; integrator dźwięku dopisuje przypadek
`BladeMury` tam, gdzie dziś czyta się `IWorld.Land`): warstwy, które mają tu
**milknąć całkowicie** — ptaki i kruki (brak miejsc na grzędy w tej krainie,
`GreatTreeScale = 0` i brak martwych drzew), owady, wiatr na koronach murów,
woda (brak wody stojącej), szelest roślinności. Zostają: bardzo cichy, równy
szum powietrza (nie podmuchy), własne kroki gracza przytłumione pyłem
(`Underfoot = Paving`, ale głośność kroków jak na ściółce × 0,5 — do decyzji
w warstwie kroków) i dźwięki Onego oraz zapowiedzi epizodu, które już istnieją
(cisza przed Onym działa tu odwrotnie: cisza jest stanem zwykłym, więc zapowiedź
musi nieść mgła i przygasanie świateł, nie zmiana dźwięku). Muzyki brak jak wszędzie.

## 7. Rozgrywka

- Teren Onego: epizody Onego od tej głębokości są głównym zagrożeniem; zwykłych
  miejsc wrogów jest połowa (`EnemySpotScale` 0,5), a Zagubieni przy kopcach
  kości jak przy cmentarzyskach (DESIGN 3.2).
- Cisza i brak wiatru zdejmują graczowi wskazówki słuchowe: słychać własne kroki
  i nic więcej, więc podejście Onego poznaje się po mgle i świetle.
- Blade kwiaty i pył nie dają osłony wzrokowej (kępy do 0,7 m, przy kucaniu
  gracz wystaje); kryjówki, szczeliny i woda działają jak wszędzie (DESIGN 5).
- Sarkofag otwarty i panele ossuaryjne to punkty orientacyjne do zapamiętania
  układu komory; stela ze zakrytą postacią zapowiada teren Onego, zanim
  pojawi się ono samo.
- Kraina nie zmienia zasad zapisu, bram ani Przesunięcia.

## 8. Czego generator jeszcze nie umie (dla integratora)

1. `LandKind.BladeMury`, `Count = 5` w `LandMap`, reguła rzędów od 11 (krok 4).
2. Wpisy w `LandProfiles` i `LandAtmospheres` z kroków 2 i 3.
3. `PropKind` dla dziesięciu modeli z kroku 5, wpisy w `PropCatalog`
   (rozmiary z tabeli w kroku 1, kolizje jak wyżej) i źródła w `PropSetBuilder`
   (`OwnMaterials = true`, bo materiały robi `BladeMuryBuilder`; folder
   `Models/Props/BladeMury`, jeden FBX na rodzaj).
4. Reguły wystroju z kroku 5 w `ChamberDresser` (osobny plik częściowy jak
   `ChamberDresser.Forest.cs`): panele na licu muru wymagają położenia przy
   ścianie węzła z obrotem do środka korytarza — ten sam mechanizm co korzenie
   `WallRoots`, tylko bez wyrwy.
5. Kwiaty jako rekwizyty są sztywne; gdyby integrator chciał je w roślinności
   (`VegetationField`), karty mają UV 0..1 na kartę i teksturę z alfą, ale
   siatka nie niesie danych roślinności (wiatr ma tu wynosić 0).

## 9. Podgląd w Play (muse5, bez zmian w kodzie gry)

Skrypt `AgentScripts/muse5/preview.cs` (akcje w `AgentScripts/muse5/action.txt`:
`build`, `day`, `night`, `advance`, `probe`) w bieżącej grze podmienia wartości
materiałów muru i posadzki na liczby z kroku 2 (materiały świata są kopiami
czasu gry, żaden asset nie jest ruszany), wyłącza roślinność załadowanej krainy
i stawia dziesięć rekwizytów przed graczem. Atmosfery nie da się nadpisać
publicznym API dokładniej niż `RequestWeather(Overcast)`, `RequestFog(Normal)`
i pora dnia, więc mgła na zrzutach jest mgłą Zarośniętych Murów, nie docelową
z kroku 3. Zrzuty 960×540: `Screenshots/look_blade_mury_preview_day.png`
i `Screenshots/look_blade_mury_preview_night.png` (poza repo, w `.gitignore`).

Ocena (muse5): w dzień mury są jasnoszare i wyraźnie inne niż oliwkowe
Zarośnięte Mury, a panel ossuaryjny, otwarty sarkofag i stela stoją czytelnie
w jednej komorze; nocą latarka wyciąga panel na biało i czaszki czyta się
z kilku metrów — to jest obraz tej krainy. Słabe strony: kamień rekwizytów
w cieniu jest prawie czarny (skan piaskowca ma ciemne plamy, a `_Tint` 0,70
ich nie znosi), kwiaty są za małe, żeby czytać się jako blade kwiaty z daleka
(widać je dopiero z bliska przy kościach), zaspa kredowa nosi wzór spoin
skanu, a trawa załadowanej krainy wchodzi w kadr mimo wyłączenia roślinności
(podgląd, nie kraina). Dwie rundy poprawek wykorzystane (rozstawienie
i rozjaśnienie materiałów); dalsze strojenie należy do integratora po
wpięciu krainy, kiedy będzie widać ją bez roślinności poprzedniej krainy.
