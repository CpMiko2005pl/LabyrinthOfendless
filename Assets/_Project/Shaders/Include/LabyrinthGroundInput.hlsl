#ifndef LABYRINTH_GROUND_INPUT_INCLUDED
#define LABYRINTH_GROUND_INPUT_INCLUDED

// Material data of Labyrinth/Ground. Every pass includes this file so that the
// UnityPerMaterial buffer is identical in all of them (SRP Batcher).

CBUFFER_START(UnityPerMaterial)
    half4 _SlabColor;
    half4 _SlabCalibration;
    half4 _CobbleColor;
    half4 _CobbleCalibration;   // xy: normal map tilt to remove, z: average luminance of the albedo
    half4 _DirtColor;
    half4 _DirtCalibration;
    half4 _LeavesColor;
    half4 _LeavesCalibration;
    half4 _MudColor;
    half4 _MudCalibration;
    half4 _JointMossColor;
    half4 _PuddleColor;
    half4 _WetSmoothness;       // x: cobbles, y: dirt, z: mud, w: leaves
    half4 _SoilColor;
    half4 _BasinTint;
    half4 _VeinColor;           // rgb: glow of the veins (Glebia); black elsewhere
    half _SlabTile;
    half _SlabSaturation;
    half _SlabWetSmoothness;
    half _ChamberEdge;
    half _CobbleTile;
    half _CobbleSaturation;
    half _DirtTile;
    half _DirtSaturation;
    half _LeavesTile;
    half _LeavesSaturation;
    half _MudTile;
    half _MudSaturation;
    half _NormalStrength;
    half _DirtAmount;
    half _DirtInOpen;
    half _MudAmount;
    half _LeavesAtWalls;
    half _LeavesScatter;
    half _LeavesCover;
    half _JointMoss;
    half _PuddleLevel;
    half _PuddleSmoothness;
    half _WetDarkening;
    half _MacroVariation;
    half _SkyOcclusionFloor;
    half _OcclusionStrength;
    half _EdgeOcclusion;
    half _SoilCover;
    half _SoilEdge;
    half _SoilMoss;
    half _SoilLeaves;
    half _WaterLine;
    half _WaterLineBand;
    half _ShoreStones;
    half _VeinIntensity;        // 0 in every land but Glebia: no veins, no emission
    half _VeinTile;
CBUFFER_END

TEXTURE2D(_SlabAlbedo);
TEXTURE2D(_SlabNormal);
TEXTURE2D(_SlabMask);       // r: ambient occlusion, g: roughness, b: height
TEXTURE2D(_CobbleAlbedo);
TEXTURE2D(_CobbleNormal);
TEXTURE2D(_CobbleMask);
TEXTURE2D(_DirtAlbedo);
TEXTURE2D(_DirtNormal);
TEXTURE2D(_DirtMask);
TEXTURE2D(_LeavesAlbedo);
TEXTURE2D(_LeavesNormal);
TEXTURE2D(_LeavesMask);
TEXTURE2D(_MudAlbedo);
TEXTURE2D(_MudNormal);
TEXTURE2D(_MudMask);
TEXTURE2D(_NoiseMap);       // four tiling noises of rising frequency, each spread evenly over 0..1
TEXTURE2D(_VeinEmissive);   // the glowing veins of Glebia on black; read only where _VeinIntensity > 0

// Two samplers serve all sixteen textures, see LabyrinthWallInput.hlsl.
SAMPLER(sampler_CobbleAlbedo);
SAMPLER(sampler_NoiseMap);

#endif
