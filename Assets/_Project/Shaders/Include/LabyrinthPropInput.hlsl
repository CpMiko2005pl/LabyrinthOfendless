#ifndef LABYRINTH_PROP_INPUT_INCLUDED
#define LABYRINTH_PROP_INPUT_INCLUDED

// Material data of Labyrinth/Prop. Every pass includes this file so that the UnityPerMaterial
// buffer is identical in all of them (SRP Batcher).

CBUFFER_START(UnityPerMaterial)
    half4 _Tint;               // average colour the albedo is graded to
    half4 _Calibration;        // x: average linear luminance of the albedo
    half4 _MossColor;
    half _Saturation;
    half _Variation;
    half _NormalStrength;
    half _Smoothness;
    half _Metallic;
    half _OcclusionStrength;
    half _MossAmount;
    half _Porosity;
    half _WetDarkening;
    half _WetSmoothness;
    half _SkyOcclusionFloor;
    half4 _GlowColor;          // light given off while the prop burns (bit 24 of the user value)
    half _GlowPattern;         // 0: even (lamp glass), 1: embers creeping in the noise (torch head)
    half4 _MossAverage;        // average linear colour of the moss albedo (rubble)
    float _TriplanarTile;      // metres per texture tile of the world projection (rubble)
    half _Wear;                // 0..1: rust varied in the world noise and bare metal rubbed on rounded bars and edges
CBUFFER_END

TEXTURE2D(_BaseMap);
TEXTURE2D(_NormalMap);
TEXTURE2D(_MaskMap);        // Poly Haven "arm": r ambient occlusion, g roughness, b metalness
TEXTURE2D(_MossMap);        // rubble only: the walls' moss scan
SAMPLER(sampler_BaseMap);

#endif
