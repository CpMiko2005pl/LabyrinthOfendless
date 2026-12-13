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
