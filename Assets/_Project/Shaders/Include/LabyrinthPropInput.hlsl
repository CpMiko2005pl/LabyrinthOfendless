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
CBUFFER_END

TEXTURE2D(_BaseMap);
TEXTURE2D(_NormalMap);
TEXTURE2D(_MaskMap);        // Poly Haven "arm": r ambient occlusion, g roughness, b metalness
SAMPLER(sampler_BaseMap);

#endif
