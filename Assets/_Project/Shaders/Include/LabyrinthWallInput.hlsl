#ifndef LABYRINTH_WALL_INPUT_INCLUDED
#define LABYRINTH_WALL_INPUT_INCLUDED

// Material data of Labyrinth/Stone Wall. Every pass includes this file so that the
// UnityPerMaterial buffer is identical in all of them (SRP Batcher).

CBUFFER_START(UnityPerMaterial)
    half4 _StoneAColor;
    half4 _StoneACalibration;   // xy: normal map tilt to remove, z: average luminance of the albedo
    half4 _StoneBColor;
    half4 _StoneBCalibration;
    half4 _MossColor;
    half4 _MossCalibration;
    half4 _MossAverage;         // rgb: average linear colour of the moss albedo
    half4 _LichenColor;
    half4 _StreakColor;
    half4 _TideColor;
    half4 _StainColor;          // rgb: film tint, a: transmission at full soot (1 disables soot)
    half4 _VeinColor;           // rgb: glow of the veins (Glebia); black elsewhere
    half4 _SootColor;           // rgb: fire soot (Popielisko); read only where _SootAmount > 0
    half4 _SootBleachColor;     // rgb: heat-bleached stone (Popielisko)
    half _StoneATile;
    half _StoneASaturation;
    half _StoneANormalStrength;
    half _StoneBTile;
    half _StoneBSaturation;
    half _StoneBNormalStrength;
    half _SecondStoneAmount;
    half _MossTile;
    half _MossSaturation;
    half _MossNormalStrength;
    half _MossAmount;
    half _MossBaseHeight;
    half _MossTopReach;
    half _MossShadeBoost;
    half _MossSoftness;
    half _LichenAmount;
    half _WetBaseHeight;
    half _WetDarkening;
    half _WetSmoothness;
    half _StreakAmount;
    half _StreakLength;
    half _MacroVariation;
    half _FarVariation;
    half _SkyOcclusionFloor;
    half _OcclusionStrength;
    half _TideHeight;
    half _VeinIntensity;        // 0 in every land but Glebia: no veins, no emission
    half _VeinTile;
    half _SootAmount;           // 0 in every land but Popielisko: no soot, no bleach
CBUFFER_END

TEXTURE2D(_StoneAAlbedo);
TEXTURE2D(_StoneANormal);
TEXTURE2D(_StoneAMask);     // r: ambient occlusion, g: roughness, b: height
TEXTURE2D(_StoneBAlbedo);
TEXTURE2D(_StoneBNormal);
TEXTURE2D(_StoneBMask);
TEXTURE2D(_MossAlbedo);
TEXTURE2D(_MossNormal);
TEXTURE2D(_MossMask);
TEXTURE2D(_NoiseMap);       // four tiling noises of rising frequency, each spread evenly over 0..1
TEXTURE2D(_VeinEmissive);   // the glowing veins of Glebia on black; read only where _VeinIntensity > 0

// Two samplers serve all ten textures; a sampler per texture would run out of slots once
// URP adds its own (shadow maps, SSAO, reflection probes, cookies).
SAMPLER(sampler_StoneAAlbedo);
SAMPLER(sampler_NoiseMap);

#endif
