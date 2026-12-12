#ifndef LABYRINTH_ORIGIN_INCLUDED
#define LABYRINTH_ORIGIN_INCLUDED

// =========================================================================================
// The world re-centres itself on the player's region now and then, so that coordinates stay
// small however far the player walks. Everything that is a function of the place (texture
// projection, noise, wind, fog banks) must not jump when that happens, so it is computed
// from the pattern position instead of the scene position.
//
// GLOBAL
//   _LabyrinthOrigin  xyz: add to a scene position to get the pattern position. A whole
//                     number of regions, wrapped every 36 regions so it stays small too.
//                     Set by WorldOrigin (Scripts/Maze/Runtime); zero until the first shift.
// =========================================================================================

float4 _LabyrinthOrigin;

float3 LabyrinthPatternPosition(float3 positionWS)
{
    return positionWS + _LabyrinthOrigin.xyz;
}

#endif
