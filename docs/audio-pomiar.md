# Pomiary audio

Automatyczny pomiar źródeł w `Assets/_Project/Audio/` i `Assets/_Project/Resources/`.
Poziom RMS/peak w dBFS; cisza początkowa liczona do progu −60 dBFS.
Dla plików z `loop` w nazwie: RMS różnicy końcowych/początkowych 5 ms i różnica
znormalizowanych widm (total variation 0–1) końcowych/początkowych 200 ms.

Zmierzone klipy: 161; błędy dekodowania: 0.

| Plik | s | kanały | RMS dBFS | peak dBFS | cisza pocz. s | szew 5 ms dBFS | różnica widma 200 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `Assets/_Project/Audio/Ambience/drone_dark_01.mp3` | 71.760 | 2 | -16.0 | -0.6 | 0.001 | — | — |
| `Assets/_Project/Audio/Ambience/dusk_bell_01.ogg` | 2.316 | 1 | -20.9 | 1.9 | 0.011 | — | — |
| `Assets/_Project/Audio/Ambience/fire_crackle_loop_01.mp3` | 35.000 | 2 | -33.3 | -5.5 | 0.000 | -31.8 | 0.280 |
| `Assets/_Project/Audio/Ambience/fire_crackle_loop_02.mp3` | 8.569 | 2 | -41.5 | -14.4 | 0.000 | -50.5 | 0.276 |
| `Assets/_Project/Audio/Ambience/fire_crackle_loop_03.ogg` | 3.545 | 1 | -29.2 | -6.4 | 0.004 | -37.8 | 0.332 |
| `Assets/_Project/Audio/Ambience/forest_branch_creak_01.ogg` | 6.581 | 1 | -35.9 | -6.4 | 0.000 | — | — |
| `Assets/_Project/Audio/Ambience/forest_leaves_rustle_01.ogg` | 12.940 | 1 | -17.4 | -3.6 | 0.002 | — | — |
| `Assets/_Project/Audio/Ambience/heartbeat_dread_loop_01.ogg` | 1.800 | 2 | -22.9 | -5.6 | 0.001 | -20.8 | 0.500 |
| `Assets/_Project/Audio/Ambience/horde_war_drums_loop_01.ogg` | 14.769 | 2 | -14.2 | -2.2 | 0.000 | -12.8 | 0.339 |
| `Assets/_Project/Audio/Ambience/marsh_frogs_insects_01.ogg` | 111.872 | 2 | -29.3 | -11.5 | 0.000 | — | — |
| `Assets/_Project/Audio/Ambience/night_insects_loop_01.ogg` | 222.580 | 2 | -40.9 | -17.7 | 0.000 | -40.7 | 0.324 |
| `Assets/_Project/Audio/Ambience/rain_loop_01.mp3` | 73.415 | 2 | -53.4 | -29.7 | 0.000 | -49.4 | 0.318 |
| `Assets/_Project/Audio/Ambience/rain_loop_02.ogg` | 27.000 | 2 | -22.3 | -4.9 | 0.000 | -18.8 | 0.285 |
| `Assets/_Project/Audio/Ambience/thunder_distant_01.mp3` | 51.000 | 2 | -46.5 | -12.6 | 0.043 | — | — |
| `Assets/_Project/Audio/Ambience/thunder_rain_02.ogg` | 44.373 | 2 | -22.8 | -2.5 | 0.000 | — | — |
| `Assets/_Project/Audio/Ambience/war_drum_loop_01.ogg` | 7.389 | 2 | -15.1 | 0.2 | 0.000 | -12.0 | 0.376 |
| `Assets/_Project/Audio/Ambience/water_drip_stone_loop_01.mp3` | 64.113 | 2 | -59.8 | -22.3 | 0.788 | -89.1 | 0.343 |
| `Assets/_Project/Audio/Ambience/wind_calm_loop_01.mp3` | 175.008 | 2 | -52.6 | -32.9 | 0.373 | -240.0 | 0.000 |
| `Assets/_Project/Audio/Ambience/wind_gusty_loop_01.mp3` | 71.094 | 1 | -24.2 | -5.9 | 0.000 | -24.5 | 0.294 |
| `Assets/_Project/Audio/Ambience/wind_strong_loop_01.mp3` | 24.006 | 2 | -32.1 | -12.6 | 0.000 | -34.6 | 0.311 |
| `Assets/_Project/Audio/Ambience/wind_whoosh_loop_01.ogg` | 5.959 | 2 | -30.3 | -17.3 | 0.000 | -31.1 | 0.008 |
| `Assets/_Project/Audio/Barriers/beam_crack_01.ogg` | 0.425 | 1 | -18.7 | -1.4 | 0.001 | — | — |
| `Assets/_Project/Audio/Barriers/beam_crack_02.ogg` | 0.393 | 1 | -20.9 | -1.5 | 0.001 | — | — |
| `Assets/_Project/Audio/Barriers/collapse_01.ogg` | 3.428 | 1 | -21.0 | -1.2 | 0.000 | — | — |
| `Assets/_Project/Audio/Barriers/collapse_settle_01.ogg` | 1.751 | 1 | -40.6 | -7.9 | 0.002 | — | — |
| `Assets/_Project/Audio/Barriers/gate_lift_loop_01.ogg` | 2.621 | 1 | -19.5 | -3.6 | 0.000 | -14.4 | 0.333 |
| `Assets/_Project/Audio/Barriers/gate_pry_loop_01.ogg` | 4.975 | 1 | -20.6 | -2.8 | 0.000 | -32.3 | 0.404 |
| `Assets/_Project/Audio/Barriers/gate_raised_01.ogg` | 1.598 | 1 | -25.8 | -3.0 | 0.002 | — | — |
| `Assets/_Project/Audio/Barriers/gate_release_01.ogg` | 0.500 | 1 | -27.4 | -4.2 | 0.001 | — | — |
| `Assets/_Project/Audio/Barriers/gate_slam_01.ogg` | 1.669 | 1 | -14.6 | -0.7 | 0.000 | — | — |
| `Assets/_Project/Audio/Barriers/gate_slam_02.ogg` | 1.795 | 1 | -15.1 | -0.7 | 0.000 | — | — |
| `Assets/_Project/Audio/Barriers/gate_slam_03.ogg` | 1.560 | 1 | -14.7 | -1.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Creatures/crow_caw_01.mp3` | 0.385 | 1 | -11.4 | -0.4 | 0.000 | — | — |
| `Assets/_Project/Audio/Creatures/crow_caw_02.mp3` | 0.424 | 1 | -13.3 | -0.4 | 0.000 | — | — |
| `Assets/_Project/Audio/Creatures/crow_caw_03.mp3` | 0.632 | 1 | -12.8 | -0.3 | 0.000 | — | — |
| `Assets/_Project/Audio/Creatures/crow_caw_04.mp3` | 0.432 | 2 | -20.0 | -6.1 | 0.051 | — | — |
| `Assets/_Project/Audio/Creatures/crow_caw_05.ogg` | 0.603 | 1 | -19.2 | -3.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Creatures/crow_caw_06.wav` | 0.546 | 2 | -27.4 | -14.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Creatures/crow_flock_01.mp3` | 107.524 | 2 | -37.7 | -18.6 | 0.060 | — | — |
| `Assets/_Project/Audio/Creatures/crow_flock_02.ogg` | 9.344 | 1 | -25.2 | -6.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Creatures/hunter_horn_01.ogg` | 5.147 | 1 | -22.1 | -10.5 | 0.000 | — | — |
| `Assets/_Project/Audio/Creatures/hunter_whistle_01.ogg` | 2.111 | 1 | -20.4 | -8.5 | 0.000 | — | — |
| `Assets/_Project/Audio/Creatures/owl_hoot_01.ogg` | 6.600 | 1 | -34.4 | -14.0 | 0.051 | — | — |
| `Assets/_Project/Audio/Cultists/cultist_ritual_chant_loop_01.ogg` (-4.8 dB) | 41.185 | 2 | -25.3 → -30.2 | -6.2 → -10.9 | 1.598 → 1.599 | -90.0 → -101.4 | 0.500 → 0.500 |
| `Assets/_Project/Audio/Footsteps/footstep_grass_01.ogg` | 0.778 | 2 | -29.9 | -1.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_grass_02.ogg` | 0.674 | 2 | -28.8 | -1.2 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_grass_03.ogg` | 0.692 | 2 | -29.5 | -1.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_grass_04.ogg` | 0.669 | 2 | -29.5 | -0.9 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_grass_05.ogg` | 0.590 | 2 | -28.5 | -1.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_gravel_01.ogg` | 0.704 | 2 | -42.5 | -15.4 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_leaves_01.ogg` | 0.391 | 2 | -46.1 | -22.6 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_leaves_02.ogg` | 0.474 | 2 | -51.9 | -29.9 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_mud_01.wav` | 1.120 | 2 | -53.4 | -24.7 | 0.005 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_mud_02.wav` | 0.700 | 2 | -51.1 | -22.1 | 0.015 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_mud_03.wav` | 0.800 | 2 | -50.8 | -23.7 | 0.005 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_mud_04.wav` | 1.000 | 2 | -52.7 | -25.2 | 0.004 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_mud_05.wav` | 1.200 | 2 | -51.5 | -23.6 | 0.018 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_mud_06.ogg` | 0.260 | 2 | -48.8 | -24.2 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_01.ogg` | 0.106 | 2 | -21.0 | -0.9 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_02.ogg` | 0.108 | 2 | -22.5 | -1.2 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_03.ogg` | 0.113 | 2 | -22.8 | -1.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_04.ogg` | 0.110 | 2 | -21.8 | -1.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_05.ogg` | 0.114 | 2 | -21.3 | -1.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_06.ogg` | 0.373 | 2 | -20.3 | 0.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_07.ogg` | 0.357 | 2 | -21.5 | -0.9 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_08.ogg` | 0.332 | 2 | -19.7 | -0.1 | 0.001 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_09.ogg` | 0.323 | 2 | -19.2 | 0.1 | 0.001 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_10.ogg` | 0.331 | 2 | -19.1 | -1.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_11.ogg` | 0.342 | 2 | -19.8 | 0.2 | 0.000 | — | — |
| `Assets/_Project/Audio/Footsteps/footstep_stone_12.ogg` | 0.293 | 2 | -36.3 | -11.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Human/body_fall_01.mp3` | 1.634 | 1 | -24.6 | -0.7 | 0.013 | — | — |
| `Assets/_Project/Audio/Human/body_fall_02.ogg` | 0.505 | 2 | -17.2 | -0.9 | 0.000 | — | — |
| `Assets/_Project/Audio/Human/body_fall_03.ogg` | 0.572 | 2 | -17.5 | -1.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Human/breathing_heavy_01.mp3` | 47.680 | 2 | -28.3 | -0.6 | 0.000 | — | — |
| `Assets/_Project/Audio/Human/breathing_heavy_02.mp3` | 11.556 | 2 | -54.0 | -30.2 | 0.963 | — | — |
| `Assets/_Project/Audio/Human/breathing_tired_01.wav` | 3.170 | 2 | -43.9 | -26.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Human/grunt_male_compilation_01.mp3` | 7.947 | 2 | -16.5 | -0.1 | 0.002 | — | — |
| `Assets/_Project/Audio/Human/grunt_pain_male_01.mp3` | 0.320 | 2 | -18.3 | -1.5 | 0.011 | — | — |
| `Assets/_Project/Audio/Human/grunt_pain_male_02.mp3` | 0.574 | 2 | -20.2 | -4.3 | 0.070 | — | — |
| `Assets/_Project/Audio/Human/melee_punch_01.ogg` | 0.649 | 2 | -18.0 | -1.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Human/melee_punch_02.ogg` | 0.536 | 2 | -17.5 | -1.2 | 0.000 | — | — |
| `Assets/_Project/Audio/Human/melee_punch_03.ogg` | 0.457 | 2 | -16.6 | -1.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Human/melee_punch_04.ogg` | 0.431 | 2 | -17.2 | -1.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Human/melee_punch_05.ogg` | 0.405 | 2 | -16.9 | -1.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Human/melee_punch_06.mp3` | 1.418 | 2 | -26.8 | 0.8 | 0.042 | — | — |
| `Assets/_Project/Audio/Impacts/bullet_ground_01.mp3` | 0.949 | 2 | -20.6 | 0.7 | 0.001 | — | — |
| `Assets/_Project/Audio/Impacts/bullet_stone_01.mp3` | 1.100 | 1 | -29.4 | -3.3 | 0.013 | — | — |
| `Assets/_Project/Audio/Impacts/bullet_stone_02.ogg` | 0.937 | 2 | -20.6 | -1.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Impacts/bullet_stone_03.ogg` | 0.869 | 2 | -21.1 | -1.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Impacts/ricochet_01.mp3` | 2.359 | 1 | -30.2 | -1.5 | 0.000 | — | — |
| `Assets/_Project/Audio/Impacts/ricochet_02.mp3` | 2.115 | 1 | -37.6 | 0.7 | 0.001 | — | — |
| `Assets/_Project/Audio/Impacts/ricochet_03.mp3` | 2.630 | 2 | -23.5 | -5.4 | 0.000 | — | — |
| `Assets/_Project/Audio/Interactions/blood_drip_01.ogg` (+4.0 dB) | 1.054 | 1 | -25.3 → -21.4 | -5.0 → -1.3 | 0.001 → 0.001 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_01.ogg` (+4.3 dB) | 0.405 | 1 | -31.0 → -27.2 | -5.3 → -1.4 | 0.004 → 0.002 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_02.ogg` (+4.7 dB) | 0.960 | 1 | -37.0 → -32.9 | -5.7 → -1.9 | 0.005 → 0.005 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_03.ogg` (+3.9 dB) | 0.818 | 1 | -34.5 → -31.0 | -4.9 → -1.8 | 0.004 → 0.004 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_04.ogg` (+1.4 dB) | 0.593 | 1 | -25.4 → -24.3 | -4.4 → -2.9 | 0.004 → 0.004 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_05.ogg` (+1.8 dB) | 0.647 | 1 | -25.8 → -24.3 | -6.1 → -4.2 | 0.005 → 0.004 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_06.ogg` (+2.7 dB) | 0.570 | 1 | -26.7 → -24.1 | -4.3 → -1.4 | 0.004 → 0.003 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_07.ogg` (+4.2 dB) | 0.910 | 1 | -30.3 → -26.4 | -5.2 → -1.5 | 0.005 → 0.004 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_08.ogg` (+4.1 dB) | 0.574 | 1 | -29.3 → -25.5 | -5.1 → -1.8 | 0.004 → 0.002 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_09.ogg` (+5.1 dB) | 0.799 | 1 | -30.6 → -25.5 | -6.1 → -1.3 | 0.004 → 0.004 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/sketchbook_page_flip_10.ogg` (+5.0 dB) | 0.836 | 1 | -31.4 → -26.2 | -7.0 → -1.7 | 0.005 → 0.002 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/sketchbook_pencil_write_01.ogg` (+2.9 dB) | 1.341 | 1 | -26.9 → -24.1 | -5.7 → -2.8 | 0.002 → 0.002 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/stone_gravel_impact_01.ogg` (+3.4 dB) | 0.128 | 1 | -25.5 → -22.5 | -4.4 → -2.2 | 0.001 → 0.001 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/stone_throw_whoosh_01.ogg` (-1.7 dB) | 0.650 | 1 | -18.3 → -20.1 | -5.1 → -7.1 | 0.002 → 0.002 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/stone_water_impact_01.ogg` (+4.6 dB) | 0.605 | 1 | -28.9 → -24.5 | -5.6 → -1.5 | 0.004 → 0.002 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/stone_water_impact_02.ogg` (+4.8 dB) | 0.688 | 1 | -34.7 → -30.1 | -5.8 → -1.4 | 0.003 → 0.002 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/trader_coin_clink_01.ogg` (+3.6 dB) | 0.568 | 1 | -31.1 → -27.9 | -4.6 → -1.0 | 0.001 → 0.001 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/trader_shutter_slide_01.ogg` (-3.0 dB) | 0.804 | 1 | -17.0 → -20.0 | -4.8 → -7.8 | 0.002 → 0.002 | — → — | — → — |
| `Assets/_Project/Audio/Interactions/trader_wall_knock_01.ogg` (+3.2 dB) | 0.541 | 1 | -29.0 → -26.1 | -4.2 → -1.2 | 0.001 → 0.001 | — → — | — → — |
| `Assets/_Project/Audio/Items/chalk_stroke_01.ogg` | 0.586 | 1 | -23.3 | -3.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Items/chalk_stroke_02.ogg` | 0.677 | 1 | -22.9 | -3.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Items/flare_burn_loop_01.ogg` | 28.264 | 1 | -25.5 | -2.4 | 0.000 | -26.6 | 0.342 |
| `Assets/_Project/Audio/Items/flare_ignite_01.ogg` | 1.169 | 1 | -23.9 | -2.4 | 0.001 | — | — |
| `Assets/_Project/Audio/Items/stone_impact_01.ogg` | 0.352 | 1 | -26.6 | -1.4 | 0.000 | — | — |
| `Assets/_Project/Audio/Items/stone_impact_02.ogg` | 0.265 | 1 | -28.2 | -1.2 | 0.003 | — | — |
| `Assets/_Project/Audio/Items/stone_impact_03.ogg` | 0.327 | 1 | -28.0 | -1.5 | 0.001 | — | — |
| `Assets/_Project/Audio/Items/stone_impact_04.ogg` | 0.297 | 1 | -30.2 | -1.6 | 0.002 | — | — |
| `Assets/_Project/Audio/Items/stone_impact_05.ogg` | 0.332 | 1 | -30.2 | -1.5 | 0.000 | — | — |
| `Assets/_Project/Audio/Items/stone_impact_06.ogg` | 0.123 | 1 | -24.9 | -1.5 | 0.000 | — | — |
| `Assets/_Project/Audio/Traps/trap_bell_tink_01.ogg` | 0.700 | 1 | -26.3 | -6.0 | 0.001 | — | — |
| `Assets/_Project/Audio/Traps/trap_bells_01.ogg` | 2.200 | 1 | -19.5 | -1.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Traps/trap_bells_02.ogg` | 2.400 | 1 | -20.3 | -1.5 | 0.000 | — | — |
| `Assets/_Project/Audio/Traps/trap_bells_03.ogg` | 1.850 | 1 | -18.8 | -0.8 | 0.001 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_dry_fire_01.mp3` | 0.287 | 1 | -22.5 | -0.3 | 0.000 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_dry_fire_02.mp3` | 0.325 | 2 | -11.0 | 0.2 | 0.000 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_dry_fire_03.mp3` | 0.987 | 2 | -21.4 | 0.5 | 0.330 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_01.wav` | 2.164 | 2 | -26.2 | 0.0 | 0.201 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_02.wav` | 2.131 | 2 | -29.6 | -2.0 | 0.117 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_03.mp3` | 1.453 | 2 | -15.3 | 0.6 | 0.000 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_04.mp3` | 1.514 | 2 | -12.4 | 2.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_gunshot_05.mp3` | 1.184 | 2 | -6.1 | 0.6 | 0.000 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_mag_change_01.mp3` | 1.500 | 2 | -19.2 | 1.1 | 0.000 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_mag_in_01.mp3` | 2.334 | 1 | -28.2 | 1.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_mag_in_02.mp3` | 2.826 | 1 | -36.7 | -3.0 | 0.005 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_mag_out_01.mp3` | 1.602 | 1 | -39.9 | -4.7 | 0.000 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_mag_out_02.mp3` | 2.936 | 1 | -51.3 | -22.9 | 0.002 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_reload_full_01.mp3` | 3.135 | 1 | -21.9 | 0.8 | 0.324 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_reload_full_02.wav` | 1.579 | 2 | -19.0 | 0.0 | 0.015 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_reload_full_03.wav` | 1.591 | 2 | -18.4 | 0.0 | 0.000 | — | — |
| `Assets/_Project/Audio/Weapons/pistol_slide_rack_01.mp3` | 4.063 | 1 | -29.2 | -0.5 | 0.005 | — | — |
| `Assets/_Project/Audio/Weather/rain_heavy_loop_01.ogg` | 100.000 | 2 | -25.2 | -0.2 | 0.000 | -17.7 | 0.305 |
| `Assets/_Project/Audio/Weather/rain_light_loop_01.ogg` | 73.415 | 2 | -29.1 | -2.8 | 0.000 | -23.7 | 0.301 |
| `Assets/_Project/Audio/Weather/thunder_close_01.ogg` | 5.265 | 2 | -23.1 | -1.0 | 0.003 | — | — |
| `Assets/_Project/Audio/Weather/thunder_close_02.ogg` | 23.173 | 2 | -19.2 | -0.9 | 0.004 | — | — |
| `Assets/_Project/Audio/Weather/thunder_close_03.ogg` | 18.500 | 2 | -23.6 | -1.1 | 0.004 | — | — |
| `Assets/_Project/Audio/Weather/thunder_far_01.ogg` | 13.500 | 2 | -18.9 | -0.9 | 0.068 | — | — |
| `Assets/_Project/Audio/Weather/thunder_far_02.ogg` | 20.000 | 2 | -21.8 | -1.0 | 0.251 | — | — |
| `Assets/_Project/Audio/Weather/thunder_far_03.ogg` | 27.807 | 2 | -18.6 | -0.9 | 0.077 | — | — |
| `Assets/_Project/Audio/Wildlife/raven_call_01.ogg` (-4.5 dB) | 0.632 | 1 | -15.5 → -20.2 | -3.2 → -8.1 | 0.001 → 0.001 | — → — | — → — |
| `Assets/_Project/Audio/Wildlife/raven_call_02.ogg` (-6.0 dB) | 0.385 | 1 | -14.0 → -20.0 | -2.7 → -9.0 | 0.001 → 0.001 | — → — | — → — |
| `Assets/_Project/Audio/Wildlife/raven_call_03.ogg` (-3.3 dB) | 0.372 | 1 | -17.4 → -20.3 | -3.1 → -7.0 | 0.061 → 0.000 | — → — | — → — |
| `Assets/_Project/Audio/Wildlife/raven_wings_01.ogg` (-0.7 dB) | 1.700 | 1 | -19.3 → -20.1 | -1.9 → -2.8 | 0.002 → 0.001 | — → — | — → — |
| `Assets/_Project/Audio/Wildlife/raven_wings_02.ogg` (-0.0 dB) | 0.842 | 1 | -21.5 → -20.1 | -1.8 → -1.5 | 0.358 → 0.000 | — → — | — → — |
| `Assets/_Project/Audio/WorldEvents/gate_slam_01.ogg` | 1.625 | 2 | -31.2 | -16.5 | 0.066 | — | — |
| `Assets/_Project/Audio/WorldEvents/shift_scrape_01.ogg` | 0.415 | 1 | -15.1 | -2.0 | 0.000 | — | — |
| `Assets/_Project/Resources/Hideouts/door_bang.ogg` | 0.328 | 1 | -20.6 | -1.0 | 0.001 | — | — |
| `Assets/_Project/Resources/Hideouts/door_bar.ogg` | 0.391 | 1 | -18.0 | -0.0 | 0.000 | — | — |
| `Assets/_Project/Resources/Hideouts/door_close.ogg` | 0.830 | 1 | -20.6 | -0.0 | 0.000 | — | — |
| `Assets/_Project/Resources/Hideouts/door_open.ogg` | 0.841 | 1 | -21.5 | -0.8 | 0.000 | — | — |

## Przed i po

Strzałka oznacza pomiar przed i po obróbce. Pozostałe pliki tylko zmierzono.

Dla przetwarzanych plików RMS wyrównano do −30 dBFS dla tła, −26 dBFS dla kroków, −18 dBFS dla bębnów pościgu, −24 dBFS dla UI i −20 dBFS dla pozostałych zdarzeń, o ile pozwala ograniczenie peaków do −1 dBFS. Zysk jest ograniczony do −24…+24 dB. Dla pętli ze skokiem ponad −35 dBFS skrypt stosuje 200 ms przenikania o stałej mocy. W zdarzeniach usuwa ciszę początkową dłuższą niż 20 ms. Dźwięki przestrzenne są mono przez ustawienia importu Unity.
