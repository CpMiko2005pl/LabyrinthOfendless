#ifndef LABYRINTH_COMMON_INCLUDED
#define LABYRINTH_COMMON_INCLUDED

// Shared by every world shader of the labyrinth (walls, ground). Include after URP's Core.hlsl.

// -----------------------------------------------------------------------------------------
// Globals. They live outside UnityPerMaterial, so they do not break the SRP Batcher.
// Every global of the project is named _Labyrinth...
// -----------------------------------------------------------------------------------------

#include "LabyrinthOrigin.hlsl"

// 0 = dry, 1 = soaked. Driven by the weather; WorldWetness.cs (Scripts/Maze/Runtime) sets the default.
float _LabyrinthWetness;

// 0 = the moss on props is alive, 1 = it is dead and dry (the Dead Forest). AtmosphereSystem
// fades it with the land the camera is in.
float _LabyrinthDryness;

// Moss as it looks in a dry land: its own brightness, the brown of dead moss, and less of it.
half3 LabyrinthDryMoss(half3 moss)
{
    half luminance = dot(moss, half3(0.2126, 0.7152, 0.0722));
    return lerp(moss, luminance * half3(1.25, 1.0, 0.68), saturate(_LabyrinthDryness));
}

// The mesh builder stores "metres below the wall top" in the vertex alpha of wall faces,
// divided by this range (FragmentMeshBuilder.TopDepthRange).
#define LABYRINTH_TOP_DEPTH_RANGE 16.0

// -----------------------------------------------------------------------------------------
// What a surface function receives and returns.
// -----------------------------------------------------------------------------------------

struct LabyrinthSurfaceInput
{
    float3 positionWS;
    half3 normalWS;       // geometric normal, normalised
    half4 color;          // vertex colour, see FragmentMeshBuilder
    half2 extra;          // uv1 of the ground mesh (soil weight, wear); zero on walls
    float viewDistance;   // metres from the camera
};

struct LabyrinthSurfaceOutput
{
    half3 albedo;
    half3 normalTS;
    half smoothness;
    half occlusion;       // from the textures; multiplied with SSAO
    half skyOcclusion;    // how much ambient light and sky reflection reach the point
    half3 tangentWS;      // direction of +u of the projection
    half3 bitangentWS;    // direction of +v of the projection
    half3 emission;       // the glowing veins of Glebia; zero in every other land
};

// The veins of Glebia breathe very slowly (docs/krainy/glebia.md §1): one pulse of
// about seven seconds, never going fully dark. Read off the usual shader clock, so no
// code has to feed it; it only ever multiplies _VeinIntensity, which is zero outside
// Glebia, so the other lands neither pay for it nor change.
half LabyrinthVeinPulse()
{
    return 0.78h + 0.22h * sin(_Time.y * 0.8976h);
}

// -----------------------------------------------------------------------------------------
// Projection. Every face of the maze is axis-aligned, so one planar projection chosen from
// the normal replaces blended triplanar mapping: a third of the texture reads.
// -----------------------------------------------------------------------------------------

struct LabyrinthProjection
{
    float2 uv;            // world metres: (along the wall, height) on sides, (x, z) on tops
    half3 tangentWS;
    half3 bitangentWS;
    half side;            // 1 on vertical faces, 0 on horizontal ones
};

LabyrinthProjection LabyrinthProject(float3 positionWS, half3 normalWS)
{
    // The textures stay where they are when the origin of the world shifts.
    positionWS = LabyrinthPatternPosition(positionWS);

    LabyrinthProjection projection;
    half3 a = abs(normalWS);

    if (a.y >= a.x && a.y >= a.z)
    {
        half s = normalWS.y >= 0.0 ? 1.0 : -1.0;
        projection.uv = float2(positionWS.x, positionWS.z * s);
        projection.tangentWS = half3(1.0, 0.0, 0.0);
        projection.bitangentWS = half3(0.0, 0.0, s);
        projection.side = 0.0;
    }
    else if (a.x >= a.z)
    {
        // u runs to the right of someone facing the wall, so textures are never mirrored.
        half s = normalWS.x >= 0.0 ? 1.0 : -1.0;
        projection.uv = float2(positionWS.z * s, positionWS.y);
        projection.tangentWS = half3(0.0, 0.0, s);
        projection.bitangentWS = half3(0.0, 1.0, 0.0);
        projection.side = 1.0;
    }
    else
    {
        half s = normalWS.z >= 0.0 ? 1.0 : -1.0;
        projection.uv = float2(-positionWS.x * s, positionWS.y);
        projection.tangentWS = half3(-s, 0.0, 0.0);
        projection.bitangentWS = half3(0.0, 1.0, 0.0);
        projection.side = 1.0;
    }

    return projection;
}

// -----------------------------------------------------------------------------------------
// Colour
// -----------------------------------------------------------------------------------------

half LabyrinthLuma(half3 color)
{
    return dot(color, half3(0.2126, 0.7152, 0.0722));
}

// Takes the scan's own colour cast and brightness out: a texture whose average luminance is
// averageLuma comes out with the average colour `tint`, keeping `saturation` of its hue.
half3 LabyrinthGrade(half3 albedo, half averageLuma, half3 tint, half saturation)
{
    half luma = LabyrinthLuma(albedo);
    half3 graded = lerp(luma.xxx, albedo, saturation);
    return graded * (tint / max(averageLuma, 0.01));
}

// LabyrinthGrade for a scan with a strong colour of its own, such as moss. LabyrinthGrade
// divides out only the brightness, so the scan's own cast is multiplied with the tint: a
// green scan under a green tint came out far greener than the tint (Moss004 averaged
// (0.058, 0.163, 0.017) linear, green 2.8 times red, for a tint of (0.089, 0.141, 0.043),
// green 1.6 times red). Here the scan's average colour,
// after the same loss of saturation, is divided out per channel, so the result averages
// exactly `tint` and keeps only the scan's variation around its own average.
half3 LabyrinthGradeColored(half3 albedo, half3 averageColor, half3 tint, half saturation)
{
    half luma = LabyrinthLuma(albedo);
    half3 graded = lerp(luma.xxx, albedo, saturation);
    half3 gradedAverage = lerp(LabyrinthLuma(averageColor).xxx, averageColor, saturation);
    return graded * (tint / max(gradedAverage, 0.005));
}

// -----------------------------------------------------------------------------------------
// Normals
// -----------------------------------------------------------------------------------------

// Unpacks a tangent-space normal and removes the constant tilt some scans carry.
half3 LabyrinthUnpackNormal(half4 packedNormal, half2 bias, half strength)
{
    half3 normal = UnpackNormal(packedNormal);
    normal.xy = (normal.xy - bias) * strength;
    return normal;
}

// -----------------------------------------------------------------------------------------
// Layer blending
// -----------------------------------------------------------------------------------------

// Weight of a layer that covers `amount` (0..1) of the surface. It appears first where
// `threshold` (usually the height of what lies underneath) is low, with an edge `softness`
// wide, instead of fading in evenly. amount 0 gives 0 everywhere, amount 1 gives 1.
half LabyrinthHeightBlend(half amount, half threshold, half softness)
{
    return saturate((amount * (1.0 + softness) - threshold) / softness);
}

// -----------------------------------------------------------------------------------------
// Water
// -----------------------------------------------------------------------------------------

// A porous surface that holds water gets darker and a little more saturated early, and
// glossy only once it is nearly soaked: from `glossStart` on, complete at wet = 1. Upright
// stone sheds its water and starts late; the ground keeps a film and starts early.
// wet is 0..1. Returns how glossy the film is, 0..1.
half LabyrinthApplyWetness(inout half3 albedo, inout half smoothness, inout half3 normalTS,
    half wet, half darkening, half wetSmoothness, half glossStart)
{
    half dark = saturate(wet * 1.6);
    half gloss = smoothstep(glossStart, 1.0, wet);
    half luma = LabyrinthLuma(albedo);
    half3 soaked = lerp(luma.xxx, albedo, 1.2) * darkening;
    albedo = lerp(albedo, soaked, dark);
    smoothness = lerp(smoothness, max(smoothness, wetSmoothness), gloss);
    normalTS.xy *= lerp(1.0, 0.8, gloss);
    return gloss;
}

#endif
