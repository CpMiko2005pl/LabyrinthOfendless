#ifndef LABYRINTH_WEATHER_INCLUDED
#define LABYRINTH_WEATHER_INCLUDED

// =========================================================================================
// Shared by the weather effects (Labyrinth/Rain, Labyrinth/Smoke). Include after URP's
// Lighting.hlsl and after Include/LabyrinthFog.hlsl.
//
//   LabyrinthParticleLight  the light on a thin, translucent particle: the sky from above,
//                           the sun or the moon, every point and spot light in reach (fires,
//                           torches, the flashlight) with forward scattering, and lightning.
//   LabyrinthFogLayerPoint  where a view ray leaves the fog layer, for things that rise above
//                           the fog: they are fogged like the sky behind them.
//
// Both effects still end in LabyrinthApplyFog, as every transparent shader must.
// =========================================================================================

// How strongly a particle throws light forward, toward a viewer who looks into the light
// through it, for the cosine between the view ray and the direction to the light.
half LabyrinthForwardScatter(half cosine, half forward)
{
    half toward = saturate(cosine);
    half toward2 = toward * toward;
    half toward8 = toward2 * toward2;
    toward8 *= toward8;
    return 1.0 + forward * (toward2 * 0.6 + toward8 * 3.0);
}

// Light falling on a particle at a world position. `viewDirWS` is the unit vector from the
// camera to the particle, `screenUV` the normalized screen position (for the clustered
// light loop), `forward` how much the particle scatters forward (0 smoke-like, 1 rain),
// `ambientScale` how much of the sky reaches it.
half3 LabyrinthParticleLight(float3 positionWS, float3 viewDirWS, float2 screenUV, half forward, half ambientScale)
{
    // The sky: the ambient probe evaluated straight up, which also carries the lightning.
    half3 light = SampleSH(half3(0.0, 1.0, 0.0)) * ambientScale;

    Light mainLight = GetMainLight(TransformWorldToShadowCoord(positionWS));
    light += mainLight.color * (mainLight.shadowAttenuation * LabyrinthForwardScatter(dot(viewDirWS, mainLight.direction), forward) * 0.35);

#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = screenUV;
    half4 shadowMask = half4(1.0, 1.0, 1.0, 1.0);
    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light local = GetAdditionalLight(lightIndex, positionWS, shadowMask);
        light += local.color * (local.distanceAttenuation * local.shadowAttenuation * LabyrinthForwardScatter(dot(viewDirWS, local.direction), forward));
    LIGHT_LOOP_END
#endif

    // The flash itself, on top of what the ambient probe already carries of it.
    light += _LabyrinthLightningColor.rgb * (_LabyrinthLightning.w * 0.3);
    return light;
}

// The point along the view ray toward `positionWS` where the ray leaves the fog layer above
// the camera (_LabyrinthFogShape.x thick, as LabyrinthSkyFogAmount takes it). A smoke column
// rising above the walls is fogged only for the way through that layer, so it can be seen
// from further away than the walls under it, as the Beacon can. Level and falling rays stay
// inside the layer and get the full distance.
float3 LabyrinthFogLayerPoint(float3 positionWS)
{
    float3 toPoint = positionWS - _WorldSpaceCameraPos;
    float distance = length(toPoint);
    float3 dir = toPoint / max(distance, 0.001);
    float throughLayer = _LabyrinthFogShape.x / max(dir.y, 0.02);
    return _WorldSpaceCameraPos + dir * min(distance, throughLayer);
}

// Size of one screen pixel at a distance from the camera, in metres.
float LabyrinthPixelSize(float distance)
{
    return distance * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
}

#endif
