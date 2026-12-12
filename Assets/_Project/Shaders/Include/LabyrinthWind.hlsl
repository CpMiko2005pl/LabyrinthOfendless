#ifndef LABYRINTH_WIND_INCLUDED
#define LABYRINTH_WIND_INCLUDED

// =========================================================================================
// The wind of the labyrinth, for anything that should move with it. Include after URP's
// Core.hlsl. The globals are set every frame by WorldWindDriver (Scripts/Maze/Runtime) from
// the static WorldWind, which computes the same gust field on the CPU (WorldWind.SampleGust)
// so that sound and gameplay can follow what the plants do.
//
// GLOBALS
//   _LabyrinthWind       xyz: unit vector the wind blows toward (y is 0), w: strength 0..1
//   _LabyrinthWindPhase  x: metres the gust fronts have travelled downwind
//                        y: sway clock, seconds (runs faster in stronger wind)
//                        z: flutter clock, seconds
//                        w: gustiness 0..1: 0 blows evenly, 1 swings between lulls and gusts
// =========================================================================================

#include "LabyrinthOrigin.hlsl"

float4 _LabyrinthWind;
float4 _LabyrinthWindPhase;

// Coordinates of a place along and across the wind, metres.
float2 LabyrinthWindSpace(float3 positionWS)
{
    positionWS = LabyrinthPatternPosition(positionWS);
    float2 direction = _LabyrinthWind.xz;
    return float2(dot(positionWS.xz, direction), dot(positionWS.xz, float2(-direction.y, direction.x)));
}

// Where the gusts are right now, 0 (lull) .. 1 (gust): two fronts of 57 m and 22 m that
// travel downwind and bend across it. Keep in step with WorldWind.SampleGust.
half LabyrinthWindGust(float2 windSpace)
{
    float along = windSpace.x - _LabyrinthWindPhase.x;
    float across = windSpace.y;
    float broad = sin(along * 0.11 + sin(across * 0.07) * 1.3);
    float fine = sin(along * 0.29 + across * 0.17 + 1.7);
    half gust = saturate(0.5 + 0.34 * broad + 0.22 * fine);
    return gust * gust * (3.0 - 2.0 * gust);
}

// How hard the wind pushes at a place right now; 1 is the full strength without gusts.
half LabyrinthWindPower(float2 windSpace)
{
    half gust = LabyrinthWindGust(windSpace);
    return _LabyrinthWind.w * lerp(1.0, 0.25 + 1.5 * gust, _LabyrinthWindPhase.w);
}

#endif
