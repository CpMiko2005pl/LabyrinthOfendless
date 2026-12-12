#ifndef LABYRINTH_FOG_INCLUDED
#define LABYRINTH_FOG_INCLUDED

#include "LabyrinthOrigin.hlsl"

// =========================================================================================
// The fog of the labyrinth, in one place. Include after URP's Core.hlsl.
//
// Two layers share one colour:
//   - distance fog: the same everywhere, clear near the camera and closing fast further away
//     (transmittance exp(-(density * distance)^2));
//   - height fog: pools on the ground and thins out exponentially with height. The path
//     through it is integrated exactly, so it is right from a tower as well as from the
//     ground. A slow noise breaks it into drifting banks.
// The colour is lighter toward the sun or the moon.
//
// WHO CALLS WHAT
//   Opaque geometry (walls, ground, props, characters, alpha-tested vegetation) does NOT
//   call anything: the full-screen pass Hidden/Labyrinth/Fog (LabyrinthFogFeature on the PC
//   renderer) fogs every opaque pixel from the depth buffer right after the skybox. Unity's
//   own fog (RenderSettings.fog) stays off, so URP's MixFog does nothing.
//
//   Transparent shaders are drawn after that pass and must fog themselves, in the fragment
//   shader, as the last step:
//       color.rgb = LabyrinthApplyFog(color.rgb, positionWS);
//   Additive effects (fire glow, muzzle flash) fade instead:
//       color.rgb *= 1.0 - LabyrinthFogAmount(positionWS);
//
//   The sky dissolves its horizon with LabyrinthSkyFogAmount(viewDirWS) and
//   LabyrinthFogColor(viewDirWS), so a far wall and the sky behind it end in the same colour.
//
// GLOBALS (set every frame by AtmosphereSystem, Scripts/Environment)
//   _LabyrinthFogDensity   x: distance fog density, 1/m
//                          y: height fog density at ground level, 1/m
//                          z: 1 / height in which the height fog falls to 37 %, 1/m
//                          w: world height of the ground, m
//   _LabyrinthFogShape     x: thickness of the fog layer above the camera, m (sky rays only)
//                          y: strength of the noise in the height fog, 0..1
//                          z: 1 / size of one noise tile, 1/m
//                          w: how much darker the fog is over the ground (looking down, and
//                             the low, near fog), 0..1
//   _LabyrinthFogOffset    xy: how far the wind has carried the noise, in tiles
//   _LabyrinthFogColor     rgb: colour of the fog looking away from the light
//   _LabyrinthFogSunColor  rgb: added looking toward the light, a: tightness of that lobe
//   _LabyrinthFogLightDir  xyz: unit vector toward the sun or the moon
//   _LabyrinthNoise        the 4-channel world noise (T_World_Noise), tiling
//
// GLOBALS (set every frame by WeatherSystem through AtmosphereSystem)
//   _LabyrinthLightning      xyz: unit vector toward the lightning flash, w: its brightness
//                            now (0 between flashes)
//   _LabyrinthLightningColor rgb: colour of the flash
// =========================================================================================

float4 _LabyrinthFogDensity;
float4 _LabyrinthFogShape;
float4 _LabyrinthFogOffset;
half4 _LabyrinthFogColor;
half4 _LabyrinthFogSunColor;
float4 _LabyrinthFogLightDir;
float4 _LabyrinthLightning;
half4 _LabyrinthLightningColor;

// Sampled with sampler_LinearRepeat, which Core.hlsl declares (GlobalSamplers.hlsl).
TEXTURE2D(_LabyrinthNoise);

// Colour of the fog seen along a view direction, darkened by `shade` (0..1) where it lies
// over the ground.
half3 LabyrinthFogColorShaded(float3 viewDirWS, half shade)
{
    half toward = saturate(dot(viewDirWS, _LabyrinthFogLightDir.xyz) * 0.5 + 0.5);
    toward = pow(toward, _LabyrinthFogSunColor.a);
    half3 color = _LabyrinthFogColor.rgb + _LabyrinthFogSunColor.rgb * toward;
    color *= 1.0 - shade;

    // A lightning flash lights the whole fog for an instant, most on the side of the flash,
    // so whatever stands in the fog shows as a dark shape against it.
    half flashToward = saturate(dot(viewDirWS, _LabyrinthLightning.xyz) * 0.5 + 0.5);
    color += _LabyrinthLightningColor.rgb * (_LabyrinthLightning.w * (0.25 + 0.75 * flashToward * flashToward * flashToward));
    return color;
}

// Colour of the fog seen along a view direction (unit vector from the camera into the scene).
// Fog lying over the ground is lit less than the air at the horizon (a land's own setting,
// 0 in most), so looking down it is darker; walls and sky meet the horizon as before.
half3 LabyrinthFogColor(float3 viewDirWS)
{
    return LabyrinthFogColorShaded(viewDirWS, _LabyrinthFogShape.w * saturate(-viewDirWS.y * 2.5));
}

// Colour of the fog in front of a surface. On top of the darker fog looking down, the first
// metre and a half over the ground within about 20 m is darker too: a flooded chamber keeps
// its contrast in the first ten metres, while far away everything still ends in the colour
// of the horizon (and of the sky behind it).
half3 LabyrinthFogColorAt(float3 viewDirWS, float3 positionWS)
{
    half look = saturate(-viewDirWS.y * 2.5);
    half low = 1.0 - saturate((positionWS.y - _LabyrinthFogDensity.w) / 1.5);
    half near = 1.0 - smoothstep(8.0, 24.0, distance(positionWS, _WorldSpaceCameraPos));
    return LabyrinthFogColorShaded(viewDirWS, _LabyrinthFogShape.w * max(look, low * near * 0.85));
}

// Optical depth of the height fog along a ray that starts at the camera, climbs rayY metres
// per metre and is `distance` metres long.
float LabyrinthHeightFogDepth(float rayY, float distance)
{
    float falloff = _LabyrinthFogDensity.z;
    float cameraHeight = max((_WorldSpaceCameraPos.y - _LabyrinthFogDensity.w) * falloff, -2.0);
    float climb = rayY * distance * falloff;
    // (1 - exp(-climb)) / climb, which tends to 1 for a level ray.
    float average = abs(climb) > 0.01 ? (1.0 - exp(-climb)) / climb : 1.0 - 0.5 * climb;
    return _LabyrinthFogDensity.y * exp(-cameraHeight) * distance * average;
}

// How much of a world position is hidden by the fog between it and the camera, 0..1.
half LabyrinthFogAmount(float3 positionWS)
{
    float3 toPoint = positionWS - _WorldSpaceCameraPos;
    float distance = length(toPoint);
    float rayY = toPoint.y / max(distance, 0.001);

    float distanceDepth = _LabyrinthFogDensity.x * distance;
    distanceDepth *= distanceDepth;

    // The banks are read a little short of the surface, so they slide over it with the
    // camera instead of looking painted on.
    float2 noiseUV = (_WorldSpaceCameraPos.xz + _LabyrinthOrigin.xz + toPoint.xz * 0.7) * _LabyrinthFogShape.z + _LabyrinthFogOffset.xy;
    half noise = SAMPLE_TEXTURE2D_LOD(_LabyrinthNoise, sampler_LinearRepeat, noiseUV, 0).r;
    float banks = 1.0 + _LabyrinthFogShape.y * (noise * 2.0 - 1.0);

    float heightDepth = LabyrinthHeightFogDepth(rayY, distance) * banks;
    return saturate(1.0 - exp(-(distanceDepth + heightDepth)));
}

// How much of the sky is hidden along a view direction: the ray leaves the fog layer after
// a path that grows toward the horizon, where the sky dissolves completely.
half LabyrinthSkyFogAmount(float3 viewDirWS)
{
    float up = max(viewDirWS.y, 0.02);
    float distanceDepth = _LabyrinthFogDensity.x * _LabyrinthFogShape.x / up;
    distanceDepth *= distanceDepth;

    float falloff = _LabyrinthFogDensity.z;
    float cameraHeight = max((_WorldSpaceCameraPos.y - _LabyrinthFogDensity.w) * falloff, -2.0);
    float heightDepth = _LabyrinthFogDensity.y * exp(-cameraHeight) / (falloff * up);

    half amount = saturate(1.0 - exp(-(distanceDepth + heightDepth)));
    // Below the horizon there is nothing but fog.
    return lerp(amount, 1.0, saturate(-viewDirWS.y * 40.0));
}

// The colour of a surface at a world position after the fog in front of it.
half3 LabyrinthApplyFog(half3 color, float3 positionWS)
{
    float3 viewDirWS = normalize(positionWS - _WorldSpaceCameraPos);
    return lerp(color, LabyrinthFogColorAt(viewDirWS, positionWS), LabyrinthFogAmount(positionWS));
}

#endif
