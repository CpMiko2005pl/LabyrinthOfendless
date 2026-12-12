# Wieczorna próba gry, 12 grudnia 2026

Próbę przeprowadził gpt1 we wspólnym edytorze Unity 6.3. Wyniki odnoszą się do kodu załadowanego w chwili danej sesji.

## Testy EditMode

Pełny przebieg od 21:01 do 21:02 dał 782 zaliczone testy i 4 niepowodzenia na 786. Wszystkie cztery dotyczą pliku `Assets/_Project/Tests/Editor/Audio/AudioConfigTests.cs`. Właścicielem według `git log -1 --format=%s -- <plik>` był **claude4** (ostatni tytuł „claude4: Leaf noise band only where the land is leaf litter”). Zgłoszenie otrzymał też Copilot, który pracował nad dźwiękami AB.

| Test | Zasób | Właściciel |
|---|---|---|
| `BuiltAsset_HasInteractionAndCultistSounds` | konfiguracja dźwięków interakcji i Wyznawców | claude4 |
| `SpatialAudioImports_AreMono` | `Assets/_Project/Audio/Interactions/trader_wall_knock_01.ogg` | claude4 |
| `SpatialAudioImports_AreMono` | `Assets/_Project/Audio/Cultists/cultist_ritual_chant_loop_01.ogg` | claude4 |
| `SpatialAudioImports_AreMono` | `Assets/_Project/Resources/Hideouts/door_open.ogg` | claude4 |
