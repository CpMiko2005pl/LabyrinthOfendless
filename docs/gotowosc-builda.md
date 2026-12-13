# Gotowość do builda Windows (pakiet AM, muse9 po claude10, 12 grudnia)

Bez uruchamiania prawdziwego builda Playera. Stan po krokach 1–5.

## Gotowe

- **Skrypty gracza kompilują się dla Win64**: menu `Tools/Labyrinth/Build/Check Player Scripts` (krok 1, claude10, `7d449da`): 59 zestawów, 0 błędów. Test `PlayerScripts_CompileForWindows` jest `Explicit` (ok. 30 s), więc pełny `test` go nie liczy.
- **Shadery z kodu**: pył Przesunięcia nie tworzy już materiału wyłącznie w runtime. `Scripts/Maze/Runtime/ShiftDustLook.cs` ładuje asset `Assets/_Project/VFX/Resources/M_ShiftDust.mat` (shader `Universal Render Pipeline/Particles/Simple Lit`, ta sama tekstura `shift_dust_2x2`, tint i ustawienia przezroczystości co wcześniej), a bez assetu robi ten sam materiał w runtime. Asset tworzy menu `Tools/Labyrinth/Build/Build Shift Dust Material` (`Editor/ShiftDustMaterialBuilder.cs`). Usunięty fallback `Standard` w `MazeMaterialSet.CreateFallback` (najpierw `pipeline.defaultShader`, potem `Universal Render Pipeline/Lit`). Test `ShadersFoundByName_AreInTheBuild` przechodzi.
- **Ścieżki `Resources.Load`**: audyt edytorowy (`BuildAudit.ResourcePaths` + `ResourceExists`) na 450 plikach gracza znalazł 55 rozstrzygalnych ścieżek i tylko dwie luki, obie zamknięte:
  - `Enemies/HunterConfig` — utworzony asset `Assets/_Project/Resources/Enemies/HunterConfig.asset` kodem edytora: wartości z `EnemyConfig.ConfigureAsHunterPrototype()` (frakcja Hunter, count 4, chase 5 m/s itd.) plus wygląd współdzielony z Zagubionych przez `ShareAppearanceFrom` (2 warianty ciał). Fallback w `HunterBootstrap` zostaje jako siatka bezpieczeństwa, ale nie jest już drogą domyślną.
  - `M_ShiftDust` — jak wyżej.
  Nowy test `ResourcePaths_ExistInResourcesFolders` pada, gdy rozstrzygalna ścieżka nie ma assetu (próg >40 ścieżek chroni przed pustym skanem).
- **Nierozstrzygalne statycznie ścieżki** (liczone w runtime, test ich nie sprawdza, do przeglądu ręcznego): `Cultists/CultistLook.cs:236` (`path`), `Items/Pickup.cs:59` (`path`), `Notes/NoteCatalog.cs:51` (`note.PicturePath`), `Player/SettingsAsset.cs:11` (`resourceName`), `Weapons/ShotImpacts.cs:44` (`path`). Nie stwierdzono dla nich braków w Play ani w smoke, ale build ich nie zweryfikuje — ryzyko zostaje po stronie danych (katalog notatek, nazwy modeli przedmiotów).
- **`Tools/build.py`**: headless build Windows na noc. Odmawia przy otwartym edytorze (`Temp/UnityLockfile` albo świeża blokada agenta w `Logs/`), buduje `-buildWindows64Player` sceny i PlayerSettings z projektu, pisze `Logs/build-last.log`, wypisuje krótkie podsumowanie, kod wyjścia 0 tylko gdy powstał exe. Sprawdzone: odmowa przy otwartym edytorze i `--help`; samego builda nie uruchamiano.

## Ustawienia builda (krok 4, tylko odczyt, nic nie zmieniono)

| Co | Stan |
|---|---|
| Sceny w buildzie | tylko `Assets/_Project/Scenes/Labyrinth.unity` włączona (`Assets/Scenes/SampleScene.unity` na dysku, wyłączona; dec. 1, muse14) |
| Firma / produkt | `CpMiko2005pl` / `LabyrinthOfendless` (dec. 2, muse14) |
| Wersja | `0.1.0` |
| Backend skryptowy | Mono2x (Standalone), API .NET Standard 2.0, Linear, MT Rendering wł. |
| Ikona / splash | Standalone 8/8 rozmiarów, przezroczyste logo gry przez 2 s, logo Unity włączone |

Żadnych ustawień nie zmieniono: zmiana firmy/produktu zmienia ścieżki zapisu (PlayerPrefs i profile), a backend IL2CPP wydłuża build i wymaga toolchainu — to decyzje na pierwszy build, nie poprawki po cichu.

## Decyzje pierwszego builda (muse14, 12 grudnia)

Zastosowane kodem edytora (`Editor/Build/FirstBuildSettings.cs`, menu `Tools/Labyrinth/Build/Apply First Build Settings`, idempotentne) i pilnowane testami `BuildReadinessTests` (`OnlyLabyrinthScene_IsEnabledInBuild`, `SampleScene_IsNotEnabledInBuild`, `CompanyName_IsSetForFirstBuild`).

1. **SampleScene poza buildem.** `Assets/Scenes/SampleScene.unity` zostaje na dysku, ale jest wyłączona w `EditorBuildSettings`; jedyna włączona scena to `Assets/_Project/Scenes/Labyrinth.unity`.
2. **Firma i nazwa produktu.** Firma `CpMiko2005pl`, produkt bez zmian `LabyrinthOfendless`, wersja bez zmian `0.1.0` — firma ustawiona zanim powstaną pierwsze zapisy graczy, bo późniejsza zmiana przenosi zapisy.
3. **Mono.** Backend skryptowy zostaje Mono2x dla Standalone (bez zmian) — pierwszy build jest diagnostyczny, a IL2CPP to osobna późniejsza decyzja.

## Czego brakuje przed pierwszym buildem

4. **Ikona i splash gotowe** (gpt3, 13 grudnia). Menu `Tools/Labyrinth/Build/Apply App Icon` przypisuje `Textures/UI/app_icon_1024.png` do wszystkich rozmiarów Standalone i dodaje `Textures/UI/splash_logo_1024.png` bez zmiany ustawień logo Unity. Sonda potwierdziła oba przypisania. Przy pierwszym buildzie na Windows pozostaje obejrzeć ikonę pliku EXE i ekran powitalny po uruchomieniu.
5. **Pełny `test` nie jest zielony** (patrz niżej) — właściciele cudzych testów muszą je domknąć przed buildem nocnym, bo build.py nie sprawdza testów.

## Testy i Play (12 grudnia, muse9)

- `test BuildReadinessTests`: **8/8** (5 z pakietu AM + 3 nowe muse14: sceny i firma).
- Pełny `test`: **902/910**. Pada 8 cudzych: `Maze.AnomalyTests.ShallowLayoutsAreUnchanged` ×2 (właściciel: integracja krain w `Maze`/`LandMap` — w drzewie leżą niezatwierdzone zmiany integratora Popieliska) oraz `UI.RunMenuPagesTests.NothingOnAPage_TouchesAnythingElse` ×6 (właściciel: menu UI w `Scripts/UI/`). Plików cudzych nie ruszano.
- `smoke`: **1/1**.
- Play (jedna sesja poniżej 3 minut, zrzut `look_shiftdust_after.png`): gra wygląda jak wcześniej (mgła, mury, bruk, pistolet, HUD 0 m). **Przesunięcia nie udało się wywołać**, więc pyłu `ShiftDust` na zrzucie nie ma i nie twierdzę, że widziałem go po zmianie; ścieżkę assetu pokrywają testy `ShadersFoundByName_AreInTheBuild` i `ResourcePaths_ExistInResourcesFolders`, a wygląd runtime bez assetu to ten sam kod `Configure` co wcześniej.

## Komenda na noc (koordynator, edytor zamknięty)

```
python Tools/build.py
```

Opcjonalnie `--output Builds/Windows/LabyrinthOfEndless.exe` (to jest domyślna ścieżka). Wynik: `Builds/Windows/LabyrinthOfEndless.exe`, log `Logs/build-last.log`, podsumowanie na stdout. Przed buildem: wyłączyć SampleScene z builda (decyzja 1) i upewnić się, że pełny `test` jest zielony.

## Pierwszy build: pierwsze uruchomienie (muse18, 13 grudnia)

Bez przebudowy, bez zmian w kodzie gry. Build mono z ok. 06:05 (`Build Finished, Result: Success`).

- **Start: tak.** Dwa uruchomienia `LabyrinthOfEndless.exe -screen-width 960 -screen-height 540 -screen-fullscreen 0` (75 s i 45 s), okno z uchwytem, proces stabilny. Zamknięte czysto po pid (re-check linii komend przed kill; nie tknięto żadnego innego procesu).
- **Menu: tak (korekta muse19, 13 grudnia: udowodnione).** Sam zrzut `Screenshots/look_build_menu.png` (976×579 z ramką okna) jest w 99,5% czarny, ze skupiskiem szarych pikseli w środku kadru (pas x 358–618, y 272–324; średnia regionu R=G=B=27,3). Obejrzany okiem przez koordynatora i muse19 jest to silnikowy napis „Display 1 / No cameras rendering”, a nie menu. Diagnoza muse19 na tym samym exe (szczegóły: `docs/dziennik.md`, wpis z 13 grudnia): pięć biegów pokazało działające menu okiem od ok. 5 s od startu (`buildfix_t5.png`, `buildfix_probe_before.png`), a kliknięcie „Tryb spaceru” wygenerowało świat i gralną próbę (`buildfix_probe_after.png`; świeży `Player.log` z liniami `[MazeWorld]`). Zrzut muse18 złapał więc przejściowe okno po splashu, w którym nie istnieje jeszcze żadna kamera (scena `Labyrinth` jest pusta, jedyna kamera to gracza po spawnie), a nie trwały czarny ekran. Luka jest zamknięta kodem w `6b56ce3`: `PlayerBootstrap` stawia po załadowaniu sceny czarną kamerę ładowania do czasu spawnu gracza, więc od następnego buildu żadna zaprezentowana klatka menu ani ładowania świata nie pokazuje tego napisu.
- **Marsz w buildzie: nie istnieje.** Przeszukano kod gry: brak obsługi argumentów linii komend (`GetCommandLineArgs` nie występuje), brak ścieżki benchmarku — marsz to wyłącznie edytorowy `Tools/unity.py march` przez `WorldMarchMenu`. Uruchomiono więc tylko najkrótszą dostępną wersję: postój na ekranie startowym.
- **Player.log: 0 wyjątków, 0 błędów, 0 brakujących assetów.** Log z uruchomienia ma 1677 bajtów: tylko init silnika (Unity 6000.3.10f1, D3D12 na RTX 2080 Ti, PhysX, Input) i nic z gry — gra na menu nic nie loguje, więc cisza w logu nie dowodzi dotarcia do menu. Jedyna linia na uwagę: `d3d12: failed to query info queue interface (0x80004002)` — standardowa, nieszkodliwa (brak warstwy debug D3D), nie błąd gry. Rotacja `Player-prev.log` potwierdza oba starty.
- **Ikona: tak.** `Screenshots/build_exe_icon.png` (32×32 z exe przez `ExtractAssociatedIcon`): w pełni kryjąca, 57 odcieni 4-bitowych, średnia R49,4 G55,8 B57,6 wobec R50,1 G56,5 B58,1 miniatury `Textures/UI/app_icon_1024.png` — exe niesie ikonę gpt3, nie domyślną.
- **Zmierzono (z systemu, oba biegi):** bieg 1 (75 s): RAM 533,2 → 533,6 MB (płasko, bez wycieku na menu), czas CPU 31,2 → 118,9 s (śr. ~1,6 rdzenia — renderowanie działa); bieg 2 (45 s): RAM 518 MB, CPU 76,2 s. To liczby procesu z zewnątrz, nie z gry.
- **Uczciwy brak:** gra nie wypisuje nigdzie klatek ani czasów (brak ścieżki pomiarowej w buildzie), więc FPS/frame-time z buildu nie ma.
- **Propozycja najmniejszego dodatku:** jeden `MonoBehaviour` tylko na `#if !UNITY_EDITOR` (albo zawsze, z przełącznikiem `--fps-log`), który co 60 klatek dopisuje do `Application.persistentDataPath/fps.csv` jedną linię: znacznik czasu, średni i p99 czas klatki z okna oraz `GC.GetTotalMemory`. Bez UI, bez wpływu na edytor; plik CSV czyta każdy agent po biegu exe. **Zbudowane (muse19, `6b56ce3`):** `Scripts/Core/PlayerFrameLog.cs` dokładnie w tej postaci (własny `RuntimeInitializeOnLoadMethod`, nagłówek CSV przy utworzeniu pliku); matematyka okna `FrameTimeWindow` ma testy EditMode 4/4, a kompilacja skryptów Playera Win64 przechodzi (61 zestawów, 0 błędów). Sam zapis w biegu potwierdzi dopiero następny build.
- **Profil gracza:** przed biegami zbackupowano `gates.json` i `TestResults.xml` do `AgentScripts/muse18/backup/` (`labyrinth-save.txt`, `sketchbook.json`, `journal.json`, `barriers.json` nie istniały); biegi nic nie dopisały (znaczniki `gates.json` bez zmian), backup przywrócono bajt w bajt (hashe równe). Edytor zostawiono jak zastano (`status=ready`, Play zatrzymane, gra nie wymagała Play w edytorze).

## Marsz w buildzie (muse20, 13 grudnia)

Zbudowane w `b84c30e` (wejście `Scripts/Maze/Runtime/MarchBootstrap.cs`, parsowanie `MarchRequest.cs`, szczegóły w `docs/dziennik.md`). Po przebudowie koordynator uruchamia głęboki marsz bez menu i bez klikania dokładnie tak:

```
Builds\Windows\LabyrinthOfEndless.exe -labyrinth-march 18 12 -screen-width 960 -screen-height 540 -screen-fullscreen 0
```

- Gra pomija menu, świat generuje się na ziarnie domyślnym (te same reguły co marsz edytorowy), ten sam `WorldMarch` idzie 18 regionów z prędkością 12 m/s, a po zakończeniu marszu proces sam wychodzi kodem 0. Raport (ta sama treść co edytorowy) ląduje w `C:\Users\user\AppData\LocalLow\CpMiko2005pl\LabyrinthOfendless\world-march-last.txt`, obok niego kopia z sygnaturą czasu `world-march-RRRRMMDD-ggmmss.txt`; `fps.csv` rośnie w tym samym folderze jak dotąd. Gdy świat nie wstanie w 600 s albo marsz nie ruszy, w `world-march-last.txt` staje jedna linia `ERROR` z przyczyną, a proces wychodzi kodem 1.
- **Uwaga przed przebudową:** w drzewie roboczym leży niezatwierdzona zmiana `ProjectSettings/ProjectSettings.asset` z `companyName: DefaultCompany` (HEAD: `CpMiko2005pl`). Z nią build zapisze raport, `fps.csv` i zapisy pod `AppData\LocalLow\DefaultCompany\LabyrinthOfendless\`, a test `CompanyName_IsSetForFirstBuild` będzie czerwony. To decyzja koordynatora/właściciela zmiany, nie muse20.
- Dowód muse20 jest edytorowy (to samo wejście runtime wywołane skryptem w Play: marsz niósł gracza, HUD 110 m, zrzut `look_buildmarch_editor.png`). Sama ścieżka exe będzie udowodniona dopiero pierwszym biegiem po przebudowie.

## Hiki przy wejściu do Głębi: rozgrzewanie wariantów shaderów (muse23, 13 grudnia)

Po przebudowie koordynator powtarza głęboki marsz w exe dokładnie tak:

```
Builds\Windows\LabyrinthOfEndless.exe -labyrinth-march 18 12 -screen-width 960 -screen-height 540 -screen-fullscreen 0
```

Co ma zobaczyć w `world-march-last.txt` i w logu:

- Żadnej klatki powyżej 150 ms w regionach 16-17 (przed naprawą: 1193,84 ms i 722,01 ms w regionie (0,16) oraz 203,76 ms w (0,17), przy ok. 0,1 ms pracy świata).
- W marszu buildowym brak klatek >150 ms w regionach 16–17 (wejście w Głębię); to jest koszt przeniesiony z wejścia do Głębi na okno czarnej kamery ładowania. Uwaga (muse24, przebudowa 4 padła na tym): sama obecność assetu kolekcji w Resources nie wystarcza — kolekcja musi być w Graphics Settings > Preloaded Shaders (builder ją tam rejestruje; bez tego build trzyma dane kolekcji, ale wycina jej programy shaderów). Korekta koordynatora po przebudowie 5 (marsz 18/12 czysty, maks. klatka 146,31 ms): linia `[ShaderWarmup] Warmed 0 variants of 0 shaders` w Player.log występuje TAKŻE przy działającej naprawie, bo Unity rozgrzewa preloadowaną kolekcję samo przy starcie i liczniki kolekcji wczytanej potem z Resources są zerowe — kryterium są klatki w marszu, nie liczby w tej linii.
- Reszta raportu jak dotąd: mediana ok. 2-3 ms, zero klatek bez gruntu.
