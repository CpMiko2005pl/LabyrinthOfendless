# Pomiary audio przed i po obróbce

Zmierzono 167 plików po dekodowaniu. Strzałka prowadzi od źródła do wyniku.
Głośność zintegrowana BS.1770 (zdarzenia krótsze niż 400 ms dopełnione ciszą). Cisza do pierwszej próbki ≥ −60 dBFS. Szczyt próbkowy, bez miksu Unity.
Pętle mają przenikanie sin/cos (200 ms, w rytmicznych 4 ms z zachowaniem okresu). Szew to RMS różnicy skrajnych 5 ms, widmo to odległość TV widm amplitudowych 200 ms. Różnica okien szumu występuje także w ciągłym nagraniu.

Odtwarzanie z plików źródłowych w Git LFS sprzed obróbki (c7bb1c4) wymaga numpy, scipy, pyloudnorm, soundfile i FFmpeg. Użyj `python Tools/audio/measure.py --apply` na kopii źródeł. Bez --apply skrypt tylko mierzy i zapisuje wynik w Logs.

| Plik | cel LUFS | s | kanały | LUFS | RMS dBFS | szczyt dBFS | cisza ms | szew dBFS | widmo |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `Assets/_Project/Audio/Ambience/drone_dark_01.mp3` | -30 | 71.760 → 71.560 | 2 | -14.3 → -30.0 | -16.0 → -31.7 | -0.6 → -16.2 | 0.5 → 0.0 | -23.3 → -39.0 | 0.480 → 0.264 |
| `Assets/_Project/Audio/Ambience/dusk_bell_01.ogg` | -20 | 2.316 | 1 | -20.1 → -20.2 | -20.9 → -21.4 | 1.9 → -1.7 | 10.6 → 10.7 | — | — |
| `Assets/_Project/Audio/Ambience/fire_crackle_loop_01.mp3` | -30 | 35.000 → 34.800 | 2 → 1 | -29.3 → -30.0 | -33.3 → -30.6 | -5.5 → -4.4 | 0.2 → 0.0 | -31.8 → -38.9 | 0.280 → 0.306 |
| `Assets/_Project/Audio/Ambience/fire_crackle_loop_02.mp3` | -30 | 8.569 → 8.369 | 2 → 1 | -43.1 → -30.0 | -41.5 → -25.3 | -14.4 → -2.2 | 0.0 | -50.5 → -35.9 | 0.276 → 0.326 |
| `Assets/_Project/Audio/Ambience/fire_crackle_loop_03.ogg` | -30 | 3.545 → 3.345 | 1 | -30.3 → -30.1 | -29.2 → -29.1 | -6.4 → -6.8 | 3.6 → 0.0 | -37.8 → -43.2 | 0.332 → 0.382 |
| `Assets/_Project/Audio/Ambience/forest_branch_creak_01.ogg` | -30 | 6.581 → 6.381 | 1 | -32.0 → -30.2 | -35.9 → -33.8 | -6.4 → -4.8 | 0.0 | -53.3 → -47.0 | 0.381 → 0.214 |
| `Assets/_Project/Audio/Ambience/forest_leaves_rustle_01.ogg` | -30 | 12.940 → 12.740 | 1 | -22.9 → -30.0 | -17.4 → -24.5 | -3.6 → -10.6 | 1.7 → 0.0 | -66.3 → -43.2 | 0.365 → 0.310 |
| `Assets/_Project/Audio/Ambience/heartbeat_dread_loop_01.ogg` | -30 | 1.800 | 2 | -21.2 → -29.9 | -22.9 → -30.9 | -5.6 → -13.6 | 0.7 → 29.1 | -20.8 → -102.8 | 0.500 |
| `Assets/_Project/Audio/Ambience/horde_war_drums_loop_01.ogg` | -18 | 14.769 | 2 | -13.9 → -18.0 | -14.2 → -18.4 | -2.2 → -6.3 | 0.0 | -12.8 → -23.2 | 0.339 → 0.349 |
| `Assets/_Project/Audio/Ambience/marsh_frogs_insects_01.ogg` | -30 | 111.872 → 111.672 | 2 | -23.4 → -30.2 | -29.3 → -36.1 | -11.5 → -18.4 | 0.0 | -29.9 → -38.3 | 0.364 → 0.303 |
| `Assets/_Project/Audio/Ambience/night_insects_loop_01.ogg` | -30 | 222.580 → 222.380 | 2 | -37.3 → -30.2 | -40.9 → -33.6 | -17.7 → -10.3 | 0.0 | -40.7 → -39.4 | 0.324 → 0.310 |
| `Assets/_Project/Audio/Ambience/rain_loop_01.mp3` | -30 | 73.415 → 73.215 | 2 | -52.0 → -30.0 | -53.4 → -31.4 | -29.7 → -7.7 | 0.1 → 0.0 | -49.4 → -34.7 | 0.318 → 0.291 |
| `Assets/_Project/Audio/Ambience/rain_loop_02.ogg` | -30 | 27.000 → 26.800 | 2 | -17.6 → -30.2 | -22.3 → -34.8 | -4.9 → -17.4 | 0.0 | -18.8 → -35.2 | 0.285 → 0.294 |
| `Assets/_Project/Audio/Ambience/thunder_distant_01.mp3` | -20 | 51.000 → 50.956 | 2 → 1 | -43.9 → -20.1 | -46.5 → -19.7 | -12.6 → -1.8 | 42.6 → 0.0 | — | — |
| `Assets/_Project/Audio/Ambience/thunder_rain_02.ogg` | -20 | 44.373 | 2 → 1 | -19.7 → -20.1 | -22.8 → -20.2 | -2.5 → -1.6 | 0.0 | — | — |
| `Assets/_Project/Audio/Ambience/war_drum_loop_01.ogg` | -18 | 7.389 | 2 | -13.7 → -18.0 | -15.1 → -19.5 | 0.2 → -4.2 | 0.0 | -12.0 → -22.3 | 0.376 → 0.453 |
| `Assets/_Project/Audio/Ambience/water_drip_stone_loop_01.mp3` | -30 | 64.113 → 63.913 | 2 → 1 | -50.0 → -30.1 | -59.8 → -36.8 | -22.3 → -1.9 | 787.7 → 2.4 | -89.1 → -67.3 | 0.343 → 0.323 |
| `Assets/_Project/Audio/Ambience/wind_calm_loop_01.mp3` | -30 | 175.008 → 174.808 | 2 | -50.0 → -30.0 | -52.6 → -32.6 | -32.9 → -12.9 | 372.6 → 162.3 | -240.0 | 0.000 → 0.500 |
| `Assets/_Project/Audio/Ambience/wind_gusty_loop_01.mp3` | -30 | 71.094 → 70.894 | 1 | -24.7 → -30.0 | -24.2 → -29.5 | -5.9 → -11.1 | 0.0 | -24.5 → -34.4 | 0.294 → 0.316 |
| `Assets/_Project/Audio/Ambience/wind_strong_loop_01.mp3` | -30 | 24.006 → 23.806 | 2 | -31.2 → -30.0 | -32.1 → -30.9 | -12.6 → -11.4 | 0.0 | -34.6 → -38.3 | 0.311 → 0.272 |
| `Assets/_Project/Audio/Ambience/wind_whoosh_loop_01.ogg` | -30 | 5.959 → 5.759 | 2 | -28.1 → -30.0 | -30.3 → -32.3 | -17.3 → -19.1 | 0.1 → 0.0 | -31.1 → -37.8 | 0.008 → 0.288 |
| `Assets/_Project/Audio/Barriers/beam_crack_01.ogg` | -20 | 0.425 | 1 | -16.4 → -20.1 | -18.7 → -22.4 | -1.4 → -5.1 | 1.0 → 1.1 | — | — |
| `Assets/_Project/Audio/Barriers/beam_crack_02.ogg` | -20 | 0.393 | 1 | -19.5 → -20.1 | -20.9 → -21.4 | -1.5 → -2.4 | 0.9 | — | — |
| `Assets/_Project/Audio/Barriers/collapse_01.ogg` | -20 | 3.428 | 1 | -19.4 → -20.1 | -21.0 → -21.7 | -1.2 → -1.9 | 0.2 → 0.4 | — | — |
| `Assets/_Project/Audio/Barriers/collapse_settle_01.ogg` | -20 | 1.751 | 1 | -37.3 → -20.4 | -40.6 → -22.9 | -7.9 → -1.5 | 1.7 → 0.0 | — | — |
| `Assets/_Project/Audio/Barriers/gate_lift_loop_01.ogg` | -20 | 2.621 → 2.421 | 1 | -19.0 → -20.1 | -19.5 → -20.5 | -3.6 → -4.4 | 0.0 | -14.4 → -47.8 | 0.333 → 0.364 |
| `Assets/_Project/Audio/Barriers/gate_pry_loop_01.ogg` | -20 | 4.975 → 4.775 | 1 | -20.3 → -20.1 | -20.6 → -20.1 | -2.8 → -2.5 | 0.0 → 0.1 | -32.3 → -55.6 | 0.404 → 0.301 |
| `Assets/_Project/Audio/Barriers/gate_raised_01.ogg` | -20 | 1.598 | 1 | -22.5 → -20.2 | -25.8 → -23.3 | -3.0 → -1.9 | 1.6 → 0.8 | — | — |
| `Assets/_Project/Audio/Barriers/gate_release_01.ogg` | -20 | 0.500 | 1 | -24.8 → -20.2 | -27.4 → -22.6 | -4.2 → -1.2 | 1.3 → 0.5 | — | — |
| `Assets/_Project/Audio/Barriers/gate_slam_01.ogg` | -20 | 1.669 | 1 | -12.8 → -20.1 | -14.6 → -21.8 | -0.7 → -7.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Barriers/gate_slam_02.ogg` | -20 | 1.795 | 1 | -12.8 → -19.9 | -15.1 → -22.3 | -0.7 → -7.6 | 0.0 | — | — |
| `Assets/_Project/Audio/Barriers/gate_slam_03.ogg` | -20 | 1.560 | 1 | -13.2 → -20.0 | -14.7 → -21.5 | -1.0 → -7.4 | 0.0 | — | — |
| `Assets/_Project/Audio/Creatures/crow_caw_01.mp3` | -20 | 0.385 | 1 | -9.9 → -20.0 | -11.4 → -21.5 | -0.4 → -10.5 | 0.0 → 0.1 | — | — |
| `Assets/_Project/Audio/Creatures/crow_caw_02.mp3` | -20 | 0.424 | 1 | -11.3 → -20.0 | -13.3 → -22.0 | -0.4 → -9.5 | 0.0 | — | — |
| `Assets/_Project/Audio/Creatures/crow_caw_03.mp3` | -20 | 0.632 | 1 | -9.8 → -20.0 | -12.8 → -23.0 | -0.3 → -10.6 | 0.1 → 0.4 | — | — |
| `Assets/_Project/Audio/Creatures/crow_caw_04.mp3` | -20 | 0.432 → 0.384 | 2 → 1 | -14.9 → -20.0 | -20.0 → -21.5 | -6.1 → -8.2 | 51.2 → 3.0 | — | — |
| `Assets/_Project/Audio/Creatures/crow_caw_05.ogg` | -20 | 0.603 | 1 | -18.9 → -20.0 | -19.2 → -20.4 | -3.0 → -4.7 | 0.0 | — | — |
| `Assets/_Project/Audio/Creatures/crow_caw_06.wav` | -20 | 0.546 | 2 → 1 | -21.7 → -20.0 | -27.4 → -22.7 | -14.1 → -12.3 | 0.0 | — | — |
| `Assets/_Project/Audio/Creatures/crow_flock_01.mp3` | -20 | 107.524 → 107.466 | 2 → 1 | -32.8 → -20.0 | -37.7 → -21.9 | -18.6 → -3.2 | 59.5 → 0.1 | — | — |
| `Assets/_Project/Audio/Creatures/crow_flock_02.ogg` | -20 | 9.344 | 1 | -23.1 → -20.0 | -25.2 → -22.1 | -6.1 → -2.2 | 0.0 | — | — |
| `Assets/_Project/Audio/Creatures/hunter_horn_01.ogg` | -20 | 5.147 | 1 | -22.5 → -20.0 | -22.1 → -19.6 | -10.5 → -8.1 | 0.0 | — | — |
| `Assets/_Project/Audio/Creatures/hunter_whistle_01.ogg` | -20 | 2.111 | 1 | -20.1 → -20.0 | -20.4 → -20.3 | -8.5 → -8.4 | 0.0 | — | — |
| `Assets/_Project/Audio/Creatures/owl_hoot_01.ogg` | -20 | 6.600 → 6.552 | 1 | -36.4 → -20.1 | -34.4 → -14.4 | -14.0 → -1.8 | 51.0 → 0.0 | — | — |
| `Assets/_Project/Audio/Cultists/cultist_ritual_chant_loop_01.ogg` | -30 | 41.185 → 40.985 | 2 → 1 | -23.2 → -30.0 | -30.2 → -33.2 | -10.9 → -13.3 | 1599.0 → 1405.7 | -101.4 → -240.0 | 0.500 |
| `Assets/_Project/Audio/Footsteps/footstep_grass_01.ogg` | -26 | 0.778 | 2 → 1 | -25.7 → -26.1 | -29.9 → -27.7 | -1.1 → -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_grass_02.ogg` | -26 | 0.674 | 2 → 1 | -24.9 → -26.2 | -28.8 → -27.6 | -1.2 → -2.0 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_grass_03.ogg` | -26 | 0.692 | 2 → 1 | -25.4 → -26.0 | -29.5 → -27.7 | -1.1 → -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_grass_04.ogg` | -26 | 0.669 | 2 → 1 | -26.0 → -26.1 | -29.5 → -27.0 | -0.9 → -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_grass_05.ogg` | -26 | 0.590 | 2 → 1 | -25.5 → -26.1 | -28.5 → -26.6 | -1.1 → -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_gravel_01.ogg` | -26 | 0.704 | 2 → 1 | -40.1 → -26.4 | -42.5 → -26.3 | -15.4 → -2.3 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_leaves_01.ogg` | -26 | 0.391 | 2 → 1 | -40.3 → -26.1 | -46.1 → -28.9 | -22.6 → -5.7 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_leaves_02.ogg` | -26 | 0.474 | 2 → 1 | -46.9 → -26.0 | -51.9 → -28.0 | -29.9 → -6.7 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_mud_01.wav` | -26 | 1.120 | 2 → 1 | -48.4 → -26.1 | -53.4 → -27.9 | -24.7 → -1.9 | 4.7 → 2.4 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_mud_02.wav` | -26 | 0.700 | 2 → 1 | -45.2 → -26.1 | -51.1 → -29.1 | -22.1 → -1.9 | 14.5 → 4.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_mud_03.wav` | -26 | 0.800 | 2 → 1 | -45.0 → -26.0 | -50.8 → -28.9 | -23.7 → -1.9 | 5.2 → 3.8 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_mud_04.wav` | -26 | 1.000 | 2 → 1 | -46.7 → -26.1 | -52.7 → -29.0 | -25.2 → -1.9 | 3.6 → 1.2 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_mud_05.wav` | -26 | 1.200 | 2 → 1 | -46.3 → -26.1 | -51.5 → -28.3 | -23.6 → -1.9 | 18.2 → 16.5 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_mud_06.ogg` | -26 | 0.260 | 2 → 1 | -45.2 → -26.3 | -48.8 → -26.9 | -24.2 → -3.8 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_01.ogg` | -26 | 0.106 | 2 → 1 | -25.5 → -26.1 | -21.0 → -18.6 | -0.9 → -2.0 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_02.ogg` | -26 | 0.108 | 2 → 1 | -27.1 → -26.1 | -22.5 → -18.3 | -1.2 → -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_03.ogg` | -26 | 0.113 | 2 → 1 | -27.0 → -26.0 | -22.8 → -18.4 | -1.0 → -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_04.ogg` | -26 | 0.110 | 2 → 1 | -26.2 → -26.0 | -21.8 → -18.3 | -1.1 → -2.0 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_05.ogg` | -26 | 0.114 | 2 → 1 | -25.4 → -26.1 | -21.3 → -19.0 | -1.0 → -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_06.ogg` | -26 | 0.373 | 2 → 1 | -16.3 → -26.2 | -20.3 → -27.2 | 0.0 → -7.1 | 0.3 → 0.5 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_07.ogg` | -26 | 0.357 | 2 → 1 | -17.2 → -26.3 | -21.5 → -27.6 | -0.9 → -7.2 | 0.1 → 0.3 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_08.ogg` | -26 | 0.332 | 2 → 1 | -15.5 → -26.3 | -19.7 → -27.4 | -0.1 → -8.4 | 0.5 → 2.1 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_09.ogg` | -26 | 0.323 | 2 → 1 | -15.2 → -26.4 | -19.2 → -27.3 | 0.1 → -8.9 | 0.8 → 0.9 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_10.ogg` | -26 | 0.331 | 2 → 1 | -14.7 → -26.3 | -19.1 → -27.7 | -1.0 → -9.6 | 0.3 → 0.8 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_11.ogg` | -26 | 0.342 | 2 → 1 | -15.4 → -26.4 | -19.8 → -27.7 | 0.2 → -8.3 | 0.3 → 0.6 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_12.ogg` | -26 | 0.293 | 2 → 1 | -35.1 → -26.4 | -36.3 → -21.8 | -11.0 → -2.3 | 0.0 | — | — |
| `Assets/_Project/Audio/Human/body_fall_01.mp3` | -20 | 1.634 | 1 | -23.8 → -20.1 | -24.6 → -20.8 | -0.7 → -1.8 | 13.1 | — | — |
| `Assets/_Project/Audio/Human/body_fall_02.ogg` | -20 | 0.505 | 2 → 1 | -15.8 → -19.9 | -17.2 → -18.4 | -0.9 → -2.0 | 0.0 → 0.1 | — | — |
| `Assets/_Project/Audio/Human/body_fall_03.ogg` | -20 | 0.572 | 2 → 1 | -18.4 → -20.0 | -17.5 → -16.3 | -1.0 → -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Human/breathing_heavy_01.mp3` | -20 | 47.680 | 2 → 1 | -24.2 → -20.1 | -28.3 → -21.1 | -0.6 → -1.0 | 0.0 | — | — |
| `Assets/_Project/Audio/Human/breathing_heavy_02.mp3` | -20 | 11.556 → 10.596 | 2 → 1 | -49.0 → -20.1 | -54.0 → -21.7 | -30.2 → -1.6 | 963.1 → 0.0 | — | — |
| `Assets/_Project/Audio/Human/breathing_tired_01.wav` | -20 | 3.170 | 2 → 1 | -40.7 → -20.0 | -43.9 → -20.2 | -26.0 → -2.3 | 0.0 | — | — |
| `Assets/_Project/Audio/Human/grunt_male_compilation_01.mp3` | -20 | 7.947 | 2 → 1 | -9.8 → -20.0 | -16.5 → -23.7 | -0.1 → -6.6 | 2.4 → 4.8 | — | — |
| `Assets/_Project/Audio/Human/grunt_pain_male_01.mp3` | -20 | 0.320 | 2 → 1 | -14.7 → -20.0 | -18.3 → -20.5 | -1.5 → -4.0 | 10.9 → 11.7 | — | — |
| `Assets/_Project/Audio/Human/grunt_pain_male_02.mp3` | -20 | 0.574 → 0.507 | 2 → 1 | -17.5 → -20.0 | -20.2 → -19.8 | -4.3 → -4.4 | 70.5 → 3.0 | — | — |
| `Assets/_Project/Audio/Human/melee_punch_01.ogg` | -20 | 0.649 | 2 → 1 | -17.9 → -20.1 | -18.0 → -17.2 | -1.0 → -1.7 | 0.1 | — | — |
| `Assets/_Project/Audio/Human/melee_punch_02.ogg` | -20 | 0.536 | 2 → 1 | -18.1 → -20.1 | -17.5 → -16.6 | -1.2 → -1.8 | 0.1 | — | — |
| `Assets/_Project/Audio/Human/melee_punch_03.ogg` | -20 | 0.457 | 2 → 1 | -17.9 → -20.1 | -16.6 → -15.9 | -1.0 → -1.9 | 0.2 | — | — |
| `Assets/_Project/Audio/Human/melee_punch_04.ogg` | -20 | 0.431 | 2 → 1 | -16.7 → -20.0 | -17.2 → -17.4 | -1.1 → -2.0 | 0.0 | — | — |
| `Assets/_Project/Audio/Human/melee_punch_05.ogg` | -20 | 0.405 | 2 → 1 | -16.5 → -20.2 | -16.9 → -17.5 | -1.1 → -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Human/melee_punch_06.mp3` | -20 | 1.418 → 1.379 | 2 → 1 | -16.7 → -20.1 | -26.8 → -25.1 | 0.8 → -1.6 | 42.2 → 2.8 | — | — |
| `Assets/_Project/Audio/Human/whisper_01.wav` | -20 | 5.000 | 1 | -20.0 | -23.3 | -1.9 | 0.4 | — | — |
| `Assets/_Project/Audio/Human/whisper_02.wav` | -20 | 4.357 | 1 | -20.0 | -23.8 | -5.3 | 0.3 | — | — |
| `Assets/_Project/Audio/Impacts/bullet_ground_01.mp3` | -20 | 0.949 | 2 → 1 | -14.0 → -20.0 | -20.6 → -23.6 | 0.7 → -2.0 | 1.5 → 1.9 | — | — |
| `Assets/_Project/Audio/Impacts/bullet_stone_01.mp3` | -20 | 1.100 | 1 | -27.3 → -20.1 | -29.4 → -23.1 | -3.3 → -1.6 | 13.2 → 3.8 | — | — |
| `Assets/_Project/Audio/Impacts/bullet_stone_02.ogg` | -20 | 0.937 | 2 → 1 | -21.8 → -20.0 | -20.6 → -16.4 | -1.1 → -1.8 | 0.0 | — | — |
| `Assets/_Project/Audio/Impacts/bullet_stone_03.ogg` | -20 | 0.869 | 2 → 1 | -22.3 → -20.1 | -21.1 → -16.7 | -1.0 → -1.5 | 0.0 | — | — |
| `Assets/_Project/Audio/Impacts/ricochet_01.mp3` | -20 | 2.359 | 1 | -26.2 → -20.1 | -30.2 → -24.0 | -1.5 → -1.6 | 0.3 → 0.0 | — | — |
| `Assets/_Project/Audio/Impacts/ricochet_02.mp3` | -20 | 2.115 | 1 | -29.2 → -21.3 | -37.6 → -28.3 | 0.7 → -1.9 | 1.5 → 0.0 | — | — |
| `Assets/_Project/Audio/Impacts/ricochet_03.mp3` | -20 | 2.630 | 2 → 1 | -21.9 → -20.0 | -23.5 → -18.8 | -5.4 → -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Interactions/bandage_rustle_01.wav` | -20 | 1.240 | 1 | -20.0 | -14.6 | -2.6 | 0.1 | — | — |
| `Assets/_Project/Audio/Interactions/blood_drip_01.ogg` | -20 | 1.054 | 1 | -18.9 → -20.0 | -21.4 → -22.5 | -1.3 → -2.0 | 0.6 | — | — |
| `Assets/_Project/Audio/Interactions/flashlight_switch_01.wav` | -20 | 0.269 | 1 | -20.1 | -19.6 | -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_01.ogg` | -24 | 0.405 | 1 | -24.1 → -24.2 | -27.2 → -27.3 | -1.4 → -3.0 | 2.1 | — | — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_02.ogg` | -24 | 0.960 | 1 | -28.6 → -24.5 | -32.9 → -28.1 | -1.9 → -2.0 | 5.0 → 2.0 | — | — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_03.ogg` | -24 | 0.818 | 1 | -26.7 → -24.3 | -31.0 → -28.8 | -1.8 → -2.4 | 4.0 → 3.6 | — | — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_04.ogg` | -24 | 0.593 | 1 | -20.9 → -24.2 | -24.3 → -27.6 | -2.9 → -5.9 | 3.9 | — | — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_05.ogg` | -24 | 0.647 | 1 | -20.7 → -24.0 | -24.3 → -27.6 | -4.2 → -6.8 | 4.0 → 4.6 | — | — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_06.ogg` | -24 | 0.570 | 1 | -21.6 → -24.2 | -24.1 → -26.6 | -1.4 → -3.8 | 3.4 | — | — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_07.ogg` | -24 | 0.910 | 1 | -20.9 → -23.5 | -26.4 → -29.0 | -1.5 → -3.9 | 4.0 → 4.1 | — | — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_08.ogg` | -24 | 0.574 | 1 | -21.7 → -24.2 | -25.5 → -28.0 | -1.8 → -4.6 | 2.0 → 3.1 | — | — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_09.ogg` | -24 | 0.799 | 1 | -21.9 → -24.0 | -25.5 → -27.6 | -1.3 → -2.9 | 4.1 | — | — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_10.ogg` | -24 | 0.836 | 1 | -21.2 → -23.9 | -26.2 → -28.8 | -1.7 → -4.2 | 1.8 | — | — |
| `Assets/_Project/Audio/Interactions/sketchbook_pencil_write_01.ogg` | -24 | 1.341 | 1 | -21.9 → -24.0 | -24.1 → -26.2 | -2.8 → -5.2 | 1.8 | — | — |
| `Assets/_Project/Audio/Interactions/stone_gravel_impact_01.ogg` | -20 | 0.128 | 1 | -27.9 → -20.3 | -22.5 → -15.9 | -2.2 → -2.0 | 1.1 → 0.5 | — | — |
| `Assets/_Project/Audio/Interactions/stone_throw_whoosh_01.ogg` | -20 | 0.650 | 1 | -18.2 → -20.1 | -20.1 → -22.0 | -7.1 → -9.2 | 1.6 | — | — |
| `Assets/_Project/Audio/Interactions/stone_water_impact_01.ogg` | -20 | 0.605 | 1 | -24.3 → -20.3 | -24.5 → -20.9 | -1.5 → -1.6 | 1.7 → 1.2 | — | — |
| `Assets/_Project/Audio/Interactions/stone_water_impact_02.ogg` | -20 | 0.688 | 1 | -25.8 → -20.3 | -30.1 → -21.8 | -1.4 → -2.2 | 1.7 → 0.9 | — | — |
| `Assets/_Project/Audio/Interactions/trader_coin_clink_01.ogg` | -20 | 0.568 | 1 | -25.9 → -20.6 | -27.9 → -21.3 | -1.0 → -1.7 | 0.9 → 0.7 | — | — |
| `Assets/_Project/Audio/Interactions/trader_shutter_slide_01.ogg` | -20 | 0.804 | 1 | -19.2 → -20.0 | -20.0 → -20.9 | -7.8 → -8.5 | 1.7 → 2.2 | — | — |
| `Assets/_Project/Audio/Interactions/trader_wall_knock_01.ogg` | -20 | 0.541 | 1 | -24.1 → -19.7 | -26.1 → -22.0 | -1.2 → -2.0 | 1.0 | — | — |
| `Assets/_Project/Audio/Interactions/ui_click_01.wav` | -24 | 0.094 | 1 | -24.1 | -16.8 | -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Interactions/ui_hover_01.wav` | -24 | 0.057 | 1 | -24.0 | -15.6 | -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Items/chalk_stroke_01.ogg` | -20 | 0.586 | 1 | -19.6 → -20.1 | -23.3 → -23.8 | -3.1 → -3.7 | 0.0 | — | — |
| `Assets/_Project/Audio/Items/chalk_stroke_02.ogg` | -20 | 0.677 | 1 | -19.5 → -20.3 | -22.9 → -23.7 | -3.1 → -4.5 | 0.0 | — | — |
| `Assets/_Project/Audio/Items/flare_burn_loop_01.ogg` | -20 | 28.264 → 28.064 | 1 | -22.9 → -20.3 | -25.5 → -22.7 | -2.4 → -1.8 | 0.0 | -26.6 → -28.3 | 0.342 → 0.316 |
| `Assets/_Project/Audio/Items/flare_ignite_01.ogg` | -20 | 1.169 | 1 | -20.9 → -19.6 | -23.9 → -22.8 | -2.4 → -2.3 | 1.0 → 0.7 | — | — |
| `Assets/_Project/Audio/Items/stone_impact_01.ogg` | -20 | 0.352 | 1 | -25.3 → -20.1 | -26.6 → -20.6 | -1.4 → -1.8 | 0.2 → 0.1 | — | — |
| `Assets/_Project/Audio/Items/stone_impact_02.ogg` | -20 | 0.265 | 1 | -26.8 → -20.4 | -28.2 → -21.8 | -1.2 → -1.8 | 3.5 → 0.0 | — | — |
| `Assets/_Project/Audio/Items/stone_impact_03.ogg` | -20 | 0.327 | 1 | -25.8 → -20.3 | -28.0 → -22.4 | -1.5 → -2.0 | 1.4 → 0.1 | — | — |
| `Assets/_Project/Audio/Items/stone_impact_04.ogg` | -20 | 0.297 | 1 | -28.3 → -20.4 | -30.2 → -22.1 | -1.6 → -2.0 | 1.5 → 0.3 | — | — |
| `Assets/_Project/Audio/Items/stone_impact_05.ogg` | -20 | 0.332 | 1 | -28.2 → -20.4 | -30.2 → -22.1 | -1.5 → -1.7 | 0.0 | — | — |
| `Assets/_Project/Audio/Items/stone_impact_06.ogg` | -20 | 0.123 | 1 | -27.0 → -20.4 | -24.9 → -18.2 | -1.5 → -2.0 | 0.0 | — | — |
| `Assets/_Project/Audio/Traps/trap_bell_tink_01.ogg` | -20 | 0.700 | 1 | -24.7 → -20.3 | -26.3 → -21.9 | -6.0 → -2.1 | 0.7 → 0.1 | — | — |
| `Assets/_Project/Audio/Traps/trap_bells_01.ogg` | -20 | 2.200 | 1 | -16.2 → -19.4 | -19.5 → -22.7 | -1.1 → -4.2 | 0.0 | — | — |
| `Assets/_Project/Audio/Traps/trap_bells_02.ogg` | -20 | 2.400 | 1 | -17.1 → -19.8 | -20.3 → -22.9 | -1.5 → -4.4 | 0.0 | — | — |
| `Assets/_Project/Audio/Traps/trap_bells_03.ogg` | -20 | 1.850 | 1 | -13.9 → -20.4 | -18.8 → -25.0 | -0.8 → -7.1 | 0.7 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_dry_fire_01.mp3` | -20 | 0.287 | 1 | -20.8 → -20.2 | -22.5 → -21.9 | -0.3 → -1.6 | 0.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_dry_fire_02.mp3` | -20 | 0.325 | 2 → 1 | -12.1 → -20.0 | -11.0 → -15.9 | 0.2 → -4.4 | 0.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_dry_fire_03.mp3` | -20 | 0.987 → 0.660 | 2 → 1 | -12.7 → -20.0 | -21.4 → -24.9 | 0.5 → -4.0 | 329.7 → 4.7 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_01.wav` | -20 | 2.164 → 1.951 | 2 → 1 | -19.8 → -20.5 | -26.2 → -12.9 | 0.0 → -1.9 | 200.6 → 0.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_02.wav` | -20 | 2.131 → 1.999 | 2 → 1 | -26.2 → -20.1 | -29.6 → -14.6 | -2.0 → -1.9 | 117.2 → 0.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_03.mp3` | -20 | 1.453 | 2 → 1 | -9.3 → -20.0 | -15.3 → -23.0 | 0.6 → -4.0 | 0.0 → 0.9 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_04.mp3` | -20 | 1.514 | 2 → 1 | -5.9 → -20.0 | -12.4 → -23.1 | 2.0 → -7.0 | 0.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_05.mp3` | -20 | 1.184 | 2 → 1 | -15.6 → -20.2 | -6.1 → -6.8 | 0.6 → -1.6 | 0.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_mag_change_01.mp3` | -20 | 1.500 | 2 → 1 | -17.1 → -20.1 | -19.2 → -19.0 | 1.1 → -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_mag_in_01.mp3` | -20 | 2.334 | 1 | -21.5 → -20.1 | -28.2 → -16.7 | 1.0 → -1.8 | 0.5 → 0.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_mag_in_02.mp3` | -20 | 2.826 | 1 | -31.7 → -20.1 | -36.7 → -24.5 | -3.0 → -1.6 | 4.5 → 0.4 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_mag_out_01.mp3` | -20 | 1.602 | 1 | -30.9 → -20.1 | -39.9 → -21.5 | -4.7 → -1.7 | 0.4 → 0.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_mag_out_02.mp3` | -20 | 2.936 | 1 | -48.4 → -20.1 | -51.3 → -23.1 | -22.9 → -1.7 | 2.0 → 0.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_reload_full_01.mp3` | -20 | 3.135 → 2.814 | 1 | -16.2 → -20.1 | -21.9 → -26.5 | 0.8 → -3.1 | 324.1 → 3.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_reload_full_02.wav` | -20 | 1.579 → 1.526 | 2 → 1 | -8.8 → -20.0 | -19.0 → -27.8 | 0.0 → -9.0 | 15.2 → 3.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_reload_full_03.wav` | -20 | 1.591 → 1.492 | 2 → 1 | -10.3 → -20.0 | -18.4 → -24.9 | 0.0 → -6.7 | 0.0 → 3.0 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_slide_rack_01.mp3` | -20 | 4.063 | 1 | -19.1 → -20.1 | -29.2 → -30.2 | -0.5 → -2.1 | 5.1 → 4.8 | — | — |
| `Assets/_Project/Audio/Weather/rain_heavy_loop_01.ogg` | -30 | 100.000 → 99.800 | 2 | -20.5 → -30.2 | -25.2 → -34.9 | -0.2 → -10.3 | 0.0 | -17.7 → -34.9 | 0.305 → 0.292 |
| `Assets/_Project/Audio/Weather/rain_light_loop_01.ogg` | -30 | 73.415 → 73.215 | 2 | -25.9 → -30.2 | -29.1 → -33.3 | -2.8 → -6.8 | 0.0 | -23.7 → -34.6 | 0.301 → 0.298 |
| `Assets/_Project/Audio/Weather/thunder_close_01.ogg` | -20 | 5.265 | 2 → 1 | -17.5 → -20.1 | -23.1 → -22.6 | -1.0 → -1.9 | 2.6 → 2.5 | — | — |
| `Assets/_Project/Audio/Weather/thunder_close_02.ogg` | -20 | 23.173 | 2 → 1 | -17.8 → -20.2 | -19.2 → -18.5 | -0.9 → -1.6 | 4.1 → 2.7 | — | — |
| `Assets/_Project/Audio/Weather/thunder_close_03.ogg` | -20 | 18.500 | 2 → 1 | -18.8 → -20.1 | -23.6 → -22.5 | -1.1 → -1.8 | 3.7 → 4.4 | — | — |
| `Assets/_Project/Audio/Weather/thunder_far_01.ogg` | -20 | 13.500 → 13.435 | 2 → 1 | -17.5 → -20.1 | -18.9 → -18.3 | -0.9 → -1.9 | 68.1 → 2.9 | — | — |
| `Assets/_Project/Audio/Weather/thunder_far_02.ogg` | -20 | 20.000 → 19.742 | 2 → 1 | -18.1 → -20.0 | -21.8 → -20.7 | -1.0 → -2.1 | 251.0 → 1.3 | — | — |
| `Assets/_Project/Audio/Weather/thunder_far_03.ogg` | -20 | 27.807 → 27.733 | 2 → 1 | -17.8 → -20.1 | -18.6 → -17.8 | -0.9 → -1.7 | 76.9 → 2.5 | — | — |
| `Assets/_Project/Audio/Wildlife/raven_call_01.ogg` | -20 | 0.632 | 1 | -17.8 → -20.0 | -20.2 → -22.5 | -8.1 → -10.2 | 1.2 → 1.5 | — | — |
| `Assets/_Project/Audio/Wildlife/raven_call_02.ogg` | -20 | 0.385 | 1 | -19.3 → -20.0 | -20.0 → -20.7 | -9.0 → -9.8 | 1.0 | — | — |
| `Assets/_Project/Audio/Wildlife/raven_call_03.ogg` | -20 | 0.372 | 1 | -19.5 → -20.1 | -20.3 → -20.9 | -7.0 → -7.8 | 0.0 | — | — |
| `Assets/_Project/Audio/Wildlife/raven_wings_01.ogg` | -20 | 1.700 | 1 | -21.1 → -20.1 | -20.1 → -19.0 | -2.8 → -1.8 | 1.0 → 0.9 | — | — |
| `Assets/_Project/Audio/Wildlife/raven_wings_02.ogg` | -20 | 0.842 | 1 | -20.0 → -20.1 | -20.1 | -1.5 → -1.9 | 0.0 | — | — |
| `Assets/_Project/Audio/WorldEvents/gate_slam_01.ogg` | -20 | 1.625 → 1.562 | 2 → 1 | -28.8 → -20.0 | -31.2 → -19.2 | -16.5 → -4.8 | 65.7 → 0.0 | — | — |
| `Assets/_Project/Audio/WorldEvents/shift_scrape_01.ogg` | -20 | 0.415 | 1 | -25.4 → -20.2 | -15.1 → -9.1 | -2.0 → -1.8 | 0.0 | — | — |
| `Assets/_Project/Resources/Hideouts/door_bang.ogg` | -20 | 0.328 | 1 | -19.8 → -20.3 | -20.6 → -21.0 | -1.0 → -1.9 | 0.5 | — | — |
| `Assets/_Project/Resources/Hideouts/door_bar.ogg` | -20 | 0.391 | 1 | -18.7 → -20.2 | -18.0 → -19.4 | -0.0 → -2.0 | 0.0 | — | — |
| `Assets/_Project/Resources/Hideouts/door_close.ogg` | -20 | 0.830 | 1 | -19.3 → -20.2 | -20.6 → -20.5 | -0.0 → -1.7 | 0.0 | — | — |
| `Assets/_Project/Resources/Hideouts/door_open.ogg` | -20 | 0.841 | 1 | -19.8 → -20.2 | -21.5 → -21.9 | -0.8 → -1.7 | 0.1 | — | — |

## gpt1 — przegląd zmian od północy 13 grudnia 2026

| Zmiana | Co było słychać przed poprawką | Reakcja po zmianie |
|---|---|---|
| Ślady i popiół (81b67fb), żar (9a65285) | Ściszony kamień, brak źródła na żarze | Sześć suchych kroków z nagrań piasku. Przy szczelinach i kopcach trzeszczy najbliższy żar. Sam odcisk nie wyzwala drugiego kroku. |
| Kładki i zasadzki (6660a5d) | Deski klasyfikowane jak kamień, ostrzeżenie z próbki łamanej belki | Sonda stóp gracza i przeciwnika odczytuje kładkę z kolizji. Cztery nagrania skrzypienia przy stopach Łowcy. Czas wybiera AmbushWarning gpt2. |
| Korony (6742c09) | Nieruchoma siatka, brak zdarzenia odpadającego kamienia | Wstrząs świata wywołuje osypkę na wysokości najbliższej korony. Brak symulacji spadających brył. |
| Klatki (b8cb87b) | Zamek, drzwi, upadek kłódki i wołania miały zdarzenia bez odbiorcy audio | Oddzielne dźwięki przy zamku, zawiasie, miejscu upadku i głowie jeńca. Obsłużono też rzut pomocnika oraz szelest kradzieży. |
| Blade Mury (60570f3) | Powietrze, standardowy krok, oddech po sprincie lub przy ranie | Cichy bruk, cztery spokojne frazy oddechu. Zadyszka ma pierwszeństwo. |
| Głębia (6bdf4da) | Czarne rozlewisko bez kolizji brzmiało jak sucha komora, żyły i monolity milczały | Dysk wody według obrotu i skali rekwizytu. Niskie pasmo przy monolicie lub pobliskim murze. Żyły są efektem shadera, źródło przybliża ich położenie najbliższą ścianą. |
| Brodzenie (155069d) | Dwa wycinki plusku po kamieniu | Osiem kroków w płytkiej wodzie wspólnych dla Mokradeł i Głębi. |
| Wyznawcy (d703ec0), para Łowców | Istnieją śpiew, sygnały i kroki | Wspólne rozpoznawanie nawierzchni i tłumienie kroków przez mur. |

Szczeble korzystają z kroków na drewnie, uwolniony jeniec z banku nawierzchni pod stopami. Strażnik woła z wysokości głowy. Ślady, nowe szaty, nieruchome szczątki, nisze i same zmiany materiałów nie dodają autonomicznych zdarzeń. Wspólny edytor nie zastępuje odsłuchu dwóch klientów.

### Poziomy 58 nowych plików po dekodowaniu

Pomiar i limiter z `Tools/audio/measure.py`. Wiersz leaves uzupełnia dwie istniejące próbki ściółki do czterech. Wszystkie kanały mono. Źródła i montaż w [ASSETS.md](../ASSETS.md).

| Bank | Liczba | Cel LUFS | Zakres LUFS | Najwyższy szczyt dBFS | Maks. cisza ms |
|---|---:|---:|---:|---:|---:|
| ash | 6 | -26 | -26.49 … -26.18 | -2.19 | 1.4 |
| bars | 4 | -20 | -20.3 … -19.99 | -1.2 | 2.9 |
| breath | 4 | -20 | -20.31 … -20.16 | -1.88 | 0.0 |
| call | 4 | -20 | -19.97 … -19.95 | -6.38 | 10.4 |
| chips | 4 | -20 | -20.44 … -20.21 | -1.64 | 0.6 |
| creak | 4 | -20 | -20.25 … -20.07 | -3.42 | 1.8 |
| deck | 6 | -26 | -26.14 … -25.99 | -3.48 | 1.4 |
| drop | 4 | -20 | -20.24 … -20.02 | -1.93 | 2.7 |
| embers_loop | 4 | -30 | -30.22 … -30.2 | -4.46 | 0.0 |
| leaves | 2 | -26 | -26.16 … -26.14 | -8.7 | 0.0 |
| lock | 4 | -20 | -20.38 … -20.2 | -1.98 | 1.8 |
| vein_loop | 4 | -30 | -29.98 … -29.96 | -13.93 | 0.6 |
| water | 8 | -26 | -26.32 … -26.14 | -2.05 | 0.7 |

### Wstępny bilans siedmiu krain z plików, bez Play

**Pomiar w Play pozostaje otwarty.** Autor zatrzymał pracę przed wejściem do edytora. Tabela zawiera tylko obliczenia gpt1 z nagrań źródłowych po obróbce. Nie potwierdza słyszalności w grze. Tło to suma mocy pętli z wagami dla dziennego korytarza, na Popielisku z żarem, w Głębi z monolitem w odległości 2 m. Zdarzenia to maksymalny RMS w oknie 85 ms, dla kroków mediana wariantów. Przyjęto liniowe tłumienie wroga na 10 m, środek panoramy 3D −3 dB i brak ściany. Bez pogłosu, kompresji importera, obróbki PreparedClips i miksu słuchacza. Podłoża kolejno bruk, woda, liście, deski, popiół, bruk, czarna woda.

| Kraina | Tło dBFS | Krok gracza | Wróg 10 m | Strzał | Wróg ponad tłem dB |
|---|---:|---:|---:|---:|---:|
| Zarośnięte Mury | -42.7 | -37.3 | -36.2 | -6.1 | 6.5 |
| Mgliste Mokradła | -41.5 | -36.5 | -35.4 | -6.1 | 6.1 |
| Martwy Las | -44.3 | -40.5 | -39.4 | -6.1 | 4.9 |
| Dzielnica Łowców | -42.7 | -34.6 | -33.5 | -6.1 | 9.2 |
| Popielisko | -46.9 | -45.4 | -41.4 | -6.1 | 5.5 |
| Blade Mury | -60.6 | -43.3 | -36.2 | -6.1 | 24.4 |
| Głębia | -56.9 | -36.5 | -35.4 | -6.1 | 21.5 |

Do powtórzenia w Play na tym komputerze przygotowano lokalne skrypty gpt1. Po wznowieniu pracy uruchomić `python AgentScripts/gpt1/playmix.py test`, potem `python AgentScripts/gpt1/analyze.py`. Pierwszy skrypt włącza kontrolowane warstwy siedmiu krain w Play i zbiera próbki AudioListener do mix.csv. Nie sprawdza położenia obiektów na mapie. Skrypty nie były uruchomione do końca.
