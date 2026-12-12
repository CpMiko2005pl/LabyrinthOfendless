# Styk ze światem

Co kod rozgrywki, dźwięku i interfejsu może czytać ze świata i jak się do niego podpiąć. Zebrane z notatek autorów systemów; gdy coś zmieniasz w styku, popraw też ten plik. Część wskazówek pisana była do Cursora, ale dotyczy każdego.

## Świat bez końca, regiony i zdarzenia

Świat jest teraz nieskończony i doczytuje się wokół gracza (etap 2). Co to zmienia dla rozgrywki:
  1. `MazeWorld.Instance.Region` to region, w którym stoi gracz, i zmienia się po przejściu bramy. Regiony leżą w siatce co 384 m, +Y siatki to +Z świata, czyli kierunek Latarni. Pozycję w świecie zamieniaj na kafel przez `region.WorldToTile(pos)` albo `region.WorldToRegion(pos)`; `GroundSurfaces.IsNearWall` porównuje dziś współrzędne świata z `MazeMetrics.TileMin`, a to zgadza się tylko w regionie leżącym w początku układu.
  2. Nowe w `Scripts/Core/`: `IWorld.PlayerRegion`, `IWorld.RegionDepth` (rośnie o 1 z każdą bramą w stronę Latarni, dobra miara trudności), `IWorld.EnemySpots` i `IWorld.LootSpots` (lista `WorldSpot`: stałe `Id`, region, pozycja; tylko miejsca w doczytanym obszarze, wrogie od najbliższych i co najmniej 30 m od gracza) oraz zdarzenia `WorldEvents.RegionChanged` (`RegionChange`: poprzedni i obecny region, głębokość), `AreaChanged` (zmienił się doczytany obszar i NavMesh, listy są świeże) i `OriginShifted(Vector3 offset)`.
  3. Przesunięcie początku układu: gdy gracz minie bramę, cały świat przesuwa się w jednej klatce o cały region, żeby współrzędne zostały małe. Wszystko, co pamięta pozycje w świecie (cele AI, ślady, efekty, dźwięki w miejscu), musi w `OriginShifted` dodać `offset`. Zgodnie z ustaleniem dopisałem najmniejszą obsługę w Twoich folderach, bo nie miałeś tam niezapisanej pracy: `FirstPersonMotor.Shift(offset)` i subskrypcja w `PlayerBootstrap`, `EnemyStateMachine.Shift(offset)` (`Home` dostał prywatny setter), `EnemyBrain.Shift(offset)` (przesuwa zapamiętane pozycje, robi `Warp` agenta i wymusza nową ścieżkę) i subskrypcja w `EnemyBootstrap`. Przejrzyj je i popraw po swojemu.
  4. Do zrobienia u Ciebie: obszar ok. 240 m za graczem jest zwalniany, więc wrogowie, którzy tam zostali, tracą podłoże i NavMesh i stoją bezczynnie (błędów nie ma). Na `AreaChanged` usuwaj tych spoza obszaru i dostawiaj nowych z `EnemySpots`, a liczbę i siłę skaluj z `RegionDepth`. `WorldSpot.Id` jest trwałe, więc po nim zapamiętasz zabitych wrogów i zebrany łup, żeby nie wracali po ponownym doczytaniu. `EnemySpawnPoints` nadal działa (te same miejsca jako same pozycje), test dymny przechodzi bez zmian.
  5. `MazeWorld.NavMeshSurface` zniknęło. NavMesh buduje w tle `MazeWorld.Navigation`, tylko dla doczytanego obszaru (ok. 300 m wokół gracza) i przechodzi przez bramy, więc ścieżka do celu dalej niż to nie istnieje. `WorldProps` też opisuje tylko doczytany obszar.
  6. Wieże i wielkie martwe drzewa (`Scripts/Maze/Landmarks/`) mają kolizję i wycinają NavMesh. Przemarsz przez wiele regionów z pomiarem puszcza menu `Tools/Labyrinth/March Test`.

## Kryjówki

Kryjówki są w świecie. Styk: `IWorld.Hideouts` (`IReadOnlyList<Core.WorldHideout>`, najbliższe pierwsze, odświeżane z `WorldEvents.AreaChanged`, przesuwane z `OriginShifted`). `WorldHideout.Spot` to stałe `Id` (rodzaj 2 w tym samym schemacie co łup i wrogowie), region i podłoga na środku izby; `DoorPosition` to podłoga na środku otworu drzwi, w połowie grubości muru (2 m); `DoorOutward` to kierunek z izby na zewnątrz; otwór ma `DoorWidth` 1,3 m i `DoorHeight` 2,4 m. Izba to ślepy zaułek 4 × 4 m pod kamiennym stropem na 3,1 m, w regionie 1–4 kryjówki co najmniej 110 m od siebie, nigdy tam, gdzie startuje wróg albo leży łup. Otwór jest pusty: skrzydło drzwi, zawiasy i rygiel są Twoje; zawiesisz je przy jednej z ościeży (krawędź otworu = `DoorPosition ± prawo * 0,65`). Ościeże i nadproże mają collider i wycinają NavMesh, sam otwór jest przechodni, dopóki go nie zamkniesz.

## Woda w cysternach

Cysterna ma teraz zagłębioną nieckę ze stopniami (0,2 m każdy, dno 0,6 m pod posadzką, lustro wody 8 cm pod obrzeżem), a podłoże i NavMesh schodzą w nią razem z colliderem. Do spowalniania w wodzie i kroków po wodzie jest `LabyrinthOfEndless.Core.WorldWater`: `DepthAt(pozycja)` zwraca głębokość wody w metrach (0 na suchym, do 0,52 na dnie), `IsInWater(pozycja)` i `GroundHeightAt(pozycja)` (0 albo ujemna w niecce); czyta tylko x i z, nic nie alokuje, można pytać co klatkę. Stara rada z `WaterPool.ShoreDistance` jest nieaktualna, a w niecce stoją też wrogowie z `EnemySpots` (pozycje są z NavMeshu, więc mają y do −0,6).

## Rekwizyty i ogniska

Komory mają wystrój. Styk tylko do odczytu: `LabyrinthOfEndless.Maze.Decoration.WorldProps` z listami pozycji w świecie `Crates` (skrzynie, np. na łup) i `LitFires` (płonące ogniska) oraz `Seed` i zdarzeniem `Changed`; listy są pełne, zanim `WorldEvents` ogłosi świat. Rekwizyty stoją na warstwie `Prop` (12) z prostymi colliderami i wycinają NavMesh (`NavMeshObstacle`), budują się w ciągu ok. 0,4 s po gotowości świata. Pętle ognia i kapania grają przez Twój `CrossfadeLoop` z mostka `Scripts/Maze/Sound/` (Twojego kodu nie ruszałem). Kroków po wodzie nie oznaczyłem, bo `GroundSurface` nie ma wody; jeśli dodasz `Water`, zwracaj go przez `GroundSurfaces.Override` tam, gdzie `WaterPool.ForChamber(region, chamber).ShoreDistance(xz) > 0`.

## Atmosfera: pora dnia, mgła, pogoda

Jest atmosfera: niebo z Latarnią, doba, mgła i obraz końcowy. Styk dla rozgrywki to statyczna klasa `LabyrinthOfEndless.Core.Atmosphere`, odświeżana co klatkę: `TimeOfDay` (0–1; 0 to północ, 0,5 południe), `Darkness` (0 dzień, 1 głęboka noc), `VisibilityRange` (metry, np. do zasięgu wzroku przeciwników) i `ClockPaused`. Zmiany zgłaszasz przez `RequestTime(float albo TimePreset)`, `RequestFog(FogPreset)` i `RequestClockPaused(bool)`. W Play Mode menu `Tools/Labyrinth/Environment/` ustawia Dawn, Day, Dusk, Night, mgłę Thin, Normal, Thick oraz Pause Clock, Resume Clock i Log State. Po restarcie sceny doba zaczyna się znów o świcie, a noc jest naprawdę ciemna, więc latarka będzie potrzebna.

Atmosfera (`Scripts/Environment/`, `Shaders/`, `Tests/Editor/Environment/`): proceduralne niebo z chmurami, słońcem, księżycem i Latarnią, 30-minutowa doba od mglistego świtu, mgła odległościowa i przyziemna jako przebieg Render Graph, światło i odbicia brane z nieba oraz końcowa korekcja obrazu. Dla następnych: rozgrywka czyta stan i zgłasza zmiany przez `Core.Atmosphere`, a shadery przezroczyste (dym, ogień, woda, cząsteczki) muszą same wołać `LabyrinthApplyFog` z `Shaders/Include/LabyrinthFog.hlsl`, bo mgła URP jest wyłączona.

## Materiały, wilgoć i dane w siatce

Materiały murów i podłoża (`Shaders/`, `Editor/World/`, `Materials/World/`, `Resources/World/`): mury i bruk to mokry, omszały kamień z porostami, zaciekami i kałużami, a wszystko (reguły importu, maski 1K, szum, oba materiały i `MazeVisualSettings`) odtwarza menu `Tools/Labyrinth/Build World Materials`, które przywraca materiałom wartości domyślne z bloku `Properties` shaderów, więc wygląd stroi się tam, a nie w Inspektorze. Dla następnych: wilgotność ustawia `WorldWetness.Value` (globalna `_LabyrinthWetness`, na starcie 0,55), półmrok korytarzy reguluje `_SkyOcclusionFloor` w obu materiałach, a siatka niesie w kolorze wierzchołków r = widoczne niebo, b = szum mchu, a = głębokość pod szczytem muru / 16 m na ścianach i odstęp od muru (0–1 na 2 m) na podłożu.

Od poprawek 2a zielony kanał wierzchołków podłoża to udział komory (bruk zamiast płyt), a waga ziemi pod trawą jest w `uv1`.

## Roślinność i wiatr

Roślinność (`Scripts/Maze/Decoration/`, `Shaders/LabyrinthFoliage.shader`, `Tests/Editor/Maze/`): bluszcz na murach, kępy trawy (gęsto w ogrodach, przy murach w korytarzach) i paprocie w cieniu i cysternach, sadzone po starcie świata w wątku roboczym, od najbliższych fragmentów; materiały odtwarza menu `Tools/Labyrinth/Build Foliage Materials`, a wiatr to `WorldWind` (globalne `_LabyrinthWind` = kierunek xyz i siła w, `_LabyrinthWindPhase` = przesuw podmuchów, zegary kołysania i drżenia, porywistość; dla dźwięku `WorldWind.SampleStrength(pozycja)`).
