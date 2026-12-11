#ifndef LABYRINTH_GROUND_SURFACE_INCLUDED
#define LABYRINTH_GROUND_SURFACE_INCLUDED

// Skeleton: plain graded cobbles, lit and occluded by the sky openness. The layers follow.
LabyrinthSurfaceOutput LabyrinthEvaluateSurface(LabyrinthSurfaceInput input)
{
    LabyrinthProjection projection = LabyrinthProject(input.positionWS, input.normalWS);
    float2 uv = projection.uv / _CobbleTile;

    half3 albedo = SAMPLE_TEXTURE2D(_CobbleAlbedo, sampler_CobbleAlbedo, uv).rgb;
    half4 mask = SAMPLE_TEXTURE2D(_CobbleMask, sampler_CobbleAlbedo, uv);

    LabyrinthSurfaceOutput output;
    output.albedo = LabyrinthGrade(albedo, _CobbleCalibration.z, _CobbleColor.rgb, _CobbleSaturation);
    output.normalTS = LabyrinthUnpackNormal(SAMPLE_TEXTURE2D(_CobbleNormal, sampler_CobbleAlbedo, uv), _CobbleCalibration.xy, _NormalStrength);
    output.smoothness = 1.0 - mask.g;
    output.occlusion = lerp(1.0, mask.r, _OcclusionStrength);
    output.skyOcclusion = lerp(_SkyOcclusionFloor, 1.0, input.color.r);
    output.tangentWS = projection.tangentWS;
    output.bitangentWS = projection.bitangentWS;
    return output;
}

#endif
