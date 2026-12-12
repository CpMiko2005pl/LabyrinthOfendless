#ifndef LABYRINTH_FOLIAGE_PASSES_INCLUDED
#define LABYRINTH_FOLIAGE_PASSES_INCLUDED

// The passes of Labyrinth/Foliage. The pass that includes this file defines one of
//     LABYRINTH_FOLIAGE_FORWARD_PASS, LABYRINTH_FOLIAGE_SHADOW_PASS,
//     LABYRINTH_FOLIAGE_DEPTH_NORMALS_PASS, or nothing for DepthOnly
// after including Core.hlsl, LabyrinthCommon.hlsl and LabyrinthFoliageInput.hlsl.
// The lit pass is modelled on URP 17.3 LitForwardPass.hlsl like Include/LabyrinthForwardPass.hlsl:
// no lightmaps and no URP fog. Foliage is opaque and alpha-tested, so the full-screen fog pass
// (Include/LabyrinthFog.hlsl) fogs it from the depth buffer.

// The normal used for lighting and for SSAO: the card's own normal, turned toward the viewer
// and bent toward the plant's volume normal so a tuft is lit as one soft shape and not as
// a fan of flat cards.
half3 LabyrinthFoliageShadingNormal(half3 cardNormalWS, half3 volumeNormalWS)
{
    return normalize(lerp(cardNormalWS, volumeNormalWS, _NormalBend));
}

#if defined(LABYRINTH_FOLIAGE_FORWARD_PASS)

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct FoliageVaryings
{
    float3 positionWS     : TEXCOORD0;
    half3 normalWS        : TEXCOORD1;
    half4 tangentWS       : TEXCOORD2;
    half4 color           : TEXCOORD3;
    float3 uvFade         : TEXCOORD4;      // xy: atlas uv, z: fade
    half3 volumeNormalWS  : TEXCOORD5;

#ifdef _ADDITIONAL_LIGHTS_VERTEX
    half3 vertexLight     : TEXCOORD6;
#endif

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord    : TEXCOORD7;
#endif

    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 8);

    float4 positionCS     : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

FoliageVaryings LabyrinthFoliageForwardVertex(FoliageAttributes input)
{
    FoliageVaryings output = (FoliageVaryings)0;

    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    FoliageVertex vertex = LabyrinthFoliageVertex(input);

    output.positionWS = vertex.positionWS;
    output.normalWS = vertex.normalWS;
    output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
    output.color = input.color;
    output.uvFade = float3(input.uv, vertex.fade);
    output.volumeNormalWS = vertex.volumeNormalWS;

    // The last argument is only read with Adaptive Probe Volumes, which this shader does not compile.
    half3 shadingNormalWS = LabyrinthFoliageShadingNormal(vertex.normalWS, vertex.volumeNormalWS);
    OUTPUT_SH4(vertex.positionWS, shadingNormalWS, GetWorldSpaceNormalizeViewDir(vertex.positionWS), output.vertexSH, output.probeOcclusion);

#ifdef _ADDITIONAL_LIGHTS_VERTEX
    output.vertexLight = VertexLighting(vertex.positionWS, shadingNormalWS);
#endif

    float4 positionCS = TransformWorldToHClip(vertex.positionWS);

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    VertexPositionInputs vertexInput = (VertexPositionInputs)0;
    vertexInput.positionWS = vertex.positionWS;
    vertexInput.positionCS = positionCS;
    output.shadowCoord = GetShadowCoord(vertexInput);
#endif

    output.positionCS = LabyrinthFoliageDiscardFaded(positionCS, vertex.fade);
    return output;
}

void LabyrinthFoliageForwardFragment(
    FoliageVaryings input
    , FRONT_FACE_TYPE isFrontFace : FRONT_FACE_SEMANTIC
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFade.xy);
    LabyrinthFoliageClip(base.a, input.uvFade.z, input.positionCS.xy);

    half random = input.color.g;
    half tip = input.color.b;

    // ---- Colour: the scan's own cast is divided out, then leaves differ a little and some are dry.
    half3 albedo = LabyrinthGradeColored(base.rgb, _AverageColor.rgb, _Tint.rgb, _Saturation);
    albedo *= 1.0 + _Variation * (random * 2.0 - 1.0);
    half dry = smoothstep(1.0 - _DryAmount, 1.0, frac(random * 7.31 + 0.13));
    albedo = lerp(albedo, LabyrinthLuma(albedo) * 2.2 * _DryColor.rgb, dry * 0.8);

    // ---- Normal: a two-sided card shows its back with the normal turned around.
    half facing = IS_FRONT_VFACE(isFrontFace, 1.0, -1.0);
    half3 cardNormalWS = normalize(input.normalWS) * facing;
    half3 tangentWS = normalize(input.tangentWS.xyz);
    half3 bitangentWS = cross(cardNormalWS, tangentWS) * input.tangentWS.w;
    half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_BaseMap, input.uvFade.xy), _NormalStrength);
    normalTS.x *= facing;

    // ---- Water: a wet leaf is a little darker and shines.
    half smoothness = _Smoothness;
    half wetness = saturate(_LabyrinthWetness);
    LabyrinthApplyWetness(albedo, smoothness, normalTS, wetness, _WetDarkening, _WetSmoothness, 0.15);

    half3 pixelNormalWS = normalize(tangentWS * normalTS.x + bitangentWS * normalTS.y + cardNormalWS * normalTS.z);
    half3 volumeNormalWS = normalize(input.volumeNormalWS);
    half3 shadingNormalWS = LabyrinthFoliageShadingNormal(pixelNormalWS, volumeNormalWS);

    SurfaceData surfaceData = (SurfaceData)0;
    surfaceData.albedo = albedo;
    surfaceData.metallic = 0.0;
    surfaceData.specular = half3(0.0, 0.0, 0.0);
    surfaceData.smoothness = smoothness;
    surfaceData.normalTS = normalTS;
    surfaceData.occlusion = 1.0;
    surfaceData.emission = half3(0.0, 0.0, 0.0);
    surfaceData.alpha = 1.0;
    surfaceData.clearCoatMask = 0.0;
    surfaceData.clearCoatSmoothness = 0.0;

    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
#if defined(DEBUG_DISPLAY)
    inputData.positionCS = input.positionCS;
#endif
    inputData.tangentToWorld = half3x3(tangentWS, bitangentWS, cardNormalWS);
    inputData.normalWS = shadingNormalWS;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    inputData.shadowCoord = input.shadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
#else
    inputData.shadowCoord = float4(0, 0, 0, 0);
#endif

#ifdef _ADDITIONAL_LIGHTS_VERTEX
    inputData.vertexLighting = input.vertexLight;
#endif

    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    inputData.shadowMask = half4(1, 1, 1, 1);
#if defined(DEBUG_DISPLAY)
    inputData.vertexSH = input.vertexSH;
#endif

#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
#endif

#if defined(_SCREEN_SPACE_IRRADIANCE)
    inputData.bakedGI = SAMPLE_GI(_ScreenSpaceIrradiance, input.positionCS.xy);
#else
    inputData.bakedGI = SAMPLE_GI(0, input.vertexSH, inputData.normalWS);
#endif

    // The same three factors as on the walls (LabyrinthForwardPass.hlsl): SSAO, the plant's
    // own shade near its foot and the sky hidden by the walls around it.
    AmbientOcclusionFactor screenSpaceOcclusion = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
    half skyOcclusion = lerp(_SkyOcclusionFloor, 1.0, input.color.r);
    half selfOcclusion = lerp(_BaseOcclusion, 1.0, tip);
    surfaceData.occlusion = screenSpaceOcclusion.indirectAmbientOcclusion * selfOcclusion * skyOcclusion;

    half4 color = UniversalFragmentPBR(inputData, surfaceData);

    // ---- Light through the leaf: the main light on the far side of the card glows through,
    // most when looking toward the light.
    Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
    half behind = saturate(dot(mainLight.direction, -cardNormalWS));
    half toward = saturate(dot(inputData.viewDirectionWS, -mainLight.direction));
    half through = behind * (0.35 + 0.65 * toward * toward) * _Translucency;
    color.rgb += albedo * _TranslucencyColor.rgb * mainLight.color
        * (mainLight.distanceAttenuation * mainLight.shadowAttenuation * through * selfOcclusion);

    outColor = half4(color.rgb, 1.0);

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#else

// ---- ShadowCaster, DepthOnly and DepthNormals: the same vertex animation and the same cut-out.

struct FoliageDepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 uvFade     : TEXCOORD0;
#if defined(LABYRINTH_FOLIAGE_DEPTH_NORMALS_PASS)
    half3 normalWS       : TEXCOORD1;
    half3 volumeNormalWS : TEXCOORD2;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

#if defined(LABYRINTH_FOLIAGE_SHADOW_PASS)

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

// Set by URP while it renders a shadow map (ShadowUtils.SetupShadowCasterConstantBuffer).
float3 _LightDirection;
float3 _LightPosition;

FoliageDepthVaryings LabyrinthFoliageShadowVertex(FoliageAttributes input)
{
    FoliageDepthVaryings output = (FoliageDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);

    FoliageVertex vertex = LabyrinthFoliageVertex(input);

#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirectionWS = normalize(_LightPosition - vertex.positionWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif

    // The card is lit from both sides: bias along the normal that faces the light.
    half3 normalWS = dot(vertex.normalWS, lightDirectionWS) < 0.0 ? -vertex.normalWS : vertex.normalWS;
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(vertex.positionWS, normalWS, lightDirectionWS));
    output.positionCS = LabyrinthFoliageDiscardFaded(ApplyShadowClamping(positionCS), vertex.fade);
    output.uvFade = float3(input.uv, vertex.fade);
    return output;
}

half4 LabyrinthFoliageShadowFragment(FoliageDepthVaryings input) : SV_TARGET
{
    UNITY_SETUP_INSTANCE_ID(input);
    half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFade.xy).a;
    LabyrinthFoliageClip(alpha, input.uvFade.z, input.positionCS.xy);
    return 0;
}

#else

FoliageDepthVaryings LabyrinthFoliageDepthVertex(FoliageAttributes input)
{
    FoliageDepthVaryings output = (FoliageDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    FoliageVertex vertex = LabyrinthFoliageVertex(input);
    output.positionCS = LabyrinthFoliageDiscardFaded(TransformWorldToHClip(vertex.positionWS), vertex.fade);
    output.uvFade = float3(input.uv, vertex.fade);
#if defined(LABYRINTH_FOLIAGE_DEPTH_NORMALS_PASS)
    output.normalWS = vertex.normalWS;
    output.volumeNormalWS = vertex.volumeNormalWS;
#endif
    return output;
}

#if defined(LABYRINTH_FOLIAGE_DEPTH_NORMALS_PASS)

void LabyrinthFoliageDepthNormalsFragment(
    FoliageDepthVaryings input
    , FRONT_FACE_TYPE isFrontFace : FRONT_FACE_SEMANTIC
    , out half4 outNormalWS : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFade.xy).a;
    LabyrinthFoliageClip(alpha, input.uvFade.z, input.positionCS.xy);

    half3 cardNormalWS = normalize(input.normalWS) * IS_FRONT_VFACE(isFrontFace, 1.0, -1.0);
    half3 normalWS = LabyrinthFoliageShadingNormal(cardNormalWS, normalize(input.volumeNormalWS));
    outNormalWS = half4(NormalizeNormalPerPixel(normalWS), 0.0);

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#else

half LabyrinthFoliageDepthOnlyFragment(FoliageDepthVaryings input) : SV_TARGET
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFade.xy).a;
    LabyrinthFoliageClip(alpha, input.uvFade.z, input.positionCS.xy);
    return input.positionCS.z;
}

#endif

#endif

#endif

#endif
