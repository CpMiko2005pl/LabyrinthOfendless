#ifndef LABYRINTH_FOLIAGE_INPUT_INCLUDED
#define LABYRINTH_FOLIAGE_INPUT_INCLUDED

// Material data, vertex layout and vertex animation of Labyrinth/Foliage. Every pass
// includes this file, so the UnityPerMaterial buffer is identical in all of them (SRP
// Batcher) and all of them move a vertex to exactly the same place.
//
// The meshes come from VegetationMeshBuilder (Scripts/Maze/Decoration):
//   normal      the card's own normal
//   tangent     along +u of the atlas cell
//   colour      r = sky openness at the plant (as on the walls)
//               g = a random number per leaf, blade or frond
//               b = 0 where the card is attached (petiole, blade foot), 1 at its tip
//               a = how far the wind may carry the vertex, as a share of _SwayAmplitude
//   uv0         atlas coordinates
//   uv1         xyz = normal of what the plant grows on or out of (the wall for ivy, up
//               for grass), used to round off the lighting of the flat cards;
//               w = place in the thinning order, 0..1: the card disappears at a distance
//               between _FadeStart (w = 0) and _FadeEnd (w = 1)

#include "LabyrinthWind.hlsl"

CBUFFER_START(UnityPerMaterial)
    half4 _Tint;
    half4 _AverageColor;        // rgb: average linear colour of the opaque texels of _BaseMap
    half4 _DryColor;
    half4 _TranslucencyColor;
    half _Saturation;
    half _Cutoff;
    half _NormalStrength;
    half _NormalBend;
    half _Variation;
    half _DryAmount;
    half _Smoothness;
    half _WetSmoothness;
    half _WetDarkening;
    half _Translucency;
    half _BaseOcclusion;
    half _SkyOcclusionFloor;
    half _SwayAmplitude;
    half _SwayFrequency;
    half _FlutterAmplitude;
    half _FlutterFrequency;
    half _WindSurfaceLock;
    half _FadeStart;
    half _FadeEnd;
    half _FadeSoftness;
    half _ForwardZTest;         // render state only; kept here so the buffer matches the properties
CBUFFER_END

TEXTURE2D(_BaseMap);        // rgb: colour, a: opacity
TEXTURE2D(_NormalMap);
SAMPLER(sampler_BaseMap);

struct FoliageAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    half4 color       : COLOR;
    float2 uv         : TEXCOORD0;
    float4 volume     : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct FoliageVertex
{
    float3 positionWS;      // after the wind
    half3 normalWS;
    half3 volumeNormalWS;
    half fade;              // above 0 while the card is visible; see LabyrinthFoliageClip
};

// A vertex whose card has faded out completely is moved outside the clip volume, so the
// triangle costs nothing. The threshold is far enough below zero that a card (at most a
// metre across) never has one vertex thrown out while another still draws pixels.
#define LABYRINTH_FOLIAGE_DISCARD_FADE -0.3

// Where the wind carries a vertex, metres. Slow sway of the whole plant downwind, with the
// gusts; a quick flutter of the card along its own normal.
float3 LabyrinthFoliageWindOffset(float3 positionWS, half3 normalWS, half3 volumeNormalWS, half4 color)
{
    float2 windSpace = LabyrinthWindSpace(positionWS);
    half power = LabyrinthWindPower(windSpace);
    half random = color.g;

    float clock = _LabyrinthWindPhase.y * _SwayFrequency;
    half slow = sin(clock - windSpace.x * 0.5 + random * 2.0);
    half quick = sin(clock * 2.7 + random * 6.2831853 + windSpace.y * 0.9);
    half lean = power * (0.55 + 0.45 * (0.65 * slow + 0.35 * quick));
    half side = power * 0.3 * sin(clock * 1.3 + random * 4.0 + windSpace.x * 0.4);

    float3 windDirection = float3(_LabyrinthWind.x, 0.0, _LabyrinthWind.z);
    float3 sideDirection = float3(-_LabyrinthWind.z, 0.0, _LabyrinthWind.x);
    half reach = color.a * _SwayAmplitude;
    float3 offset = (windDirection * lean + sideDirection * side) * reach;

    half flutter = sin(_LabyrinthWindPhase.z * _FlutterFrequency + random * 37.0 + windSpace.x * 2.3);
    offset += normalWS * (flutter * power * color.b * _FlutterAmplitude);

    // Ivy is never blown into the wall it hangs on.
    offset -= volumeNormalWS * (min(dot(offset, volumeNormalWS), 0.0) * _WindSurfaceLock);

    // A leaning stalk keeps its length: the tip comes down a little.
    offset.y -= length(offset.xz) * color.a * 0.35 * (1.0 - _WindSurfaceLock);
    return offset;
}

FoliageVertex LabyrinthFoliageVertex(FoliageAttributes input)
{
    FoliageVertex output;

    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.volumeNormalWS = TransformObjectToWorldNormal(input.volume.xyz);

    // Thinning with distance, measured to the resting place so the wind does not change it.
    float limit = lerp(_FadeStart, _FadeEnd, saturate(input.volume.w));
    output.fade = (limit - distance(positionWS, _WorldSpaceCameraPos)) / (limit * _FadeSoftness);

    // precise: the lit pass tests for depth equal to what the depth passes wrote, so every
    // pass has to arrive at the same position bit for bit.
    precise float3 moved = positionWS + LabyrinthFoliageWindOffset(positionWS, output.normalWS, output.volumeNormalWS, input.color);
    output.positionWS = moved;
    return output;
}

// Clip-space position of a vertex for the camera passes; the same in all of them.
float4 LabyrinthFoliageClipPosition(FoliageVertex vertex)
{
    precise float4 positionCS = TransformWorldToHClip(vertex.positionWS);
    return vertex.fade < LABYRINTH_FOLIAGE_DISCARD_FADE ? float4(2.0, 2.0, 2.0, 1.0) : positionCS;
}

// The same rejection for a pass that computes its own clip-space position (shadows).
float4 LabyrinthFoliageDiscardFaded(float4 positionCS, half fade)
{
    return fade < LABYRINTH_FOLIAGE_DISCARD_FADE ? float4(2.0, 2.0, 2.0, 1.0) : positionCS;
}

// Cuts the leaf shape out of the card and dissolves the card with distance. The dither
// pattern is fixed on the screen, so TAA resolves it into an even fade instead of noise.
void LabyrinthFoliageClip(half alpha, half fade, float2 pixel)
{
    half dither = InterleavedGradientNoise(pixel, 0);
    clip(min(alpha - _Cutoff, fade - dither));
}

#endif
