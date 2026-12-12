#ifndef LABYRINTH_FORWARD_PASS_INCLUDED
#define LABYRINTH_FORWARD_PASS_INCLUDED

// The lit pass of the world shaders. The shader that includes this file must already have
// included its input file and defined
//     LabyrinthSurfaceOutput LabyrinthEvaluateSurface(LabyrinthSurfaceInput input)
// A shader whose mesh carries two more numbers per vertex in uv1 defines
// LABYRINTH_VERTEX_EXTRA first; they arrive as LabyrinthSurfaceInput.extra.
// Modelled on URP 17.3 LitForwardPass.hlsl, without lightmaps (the world is generated at
// run time, nothing is baked) and without URP's fog: RenderSettings.fog stays off, so no fog
// keyword is ever set and MixFog returned the colour unchanged. The fog of the labyrinth is
// drawn over every opaque pixel by the full-screen pass (Include/LabyrinthFog.hlsl).

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    half4 color       : COLOR;
#if defined(LABYRINTH_VERTEX_EXTRA)
    float2 extra      : TEXCOORD1;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float3 positionWS : TEXCOORD0;
    half3 normalWS    : TEXCOORD1;
    half4 color       : TEXCOORD2;

#ifdef _ADDITIONAL_LIGHTS_VERTEX
    half3 vertexLight : TEXCOORD3;
#endif

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord : TEXCOORD4;
#endif

    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 5);

#if defined(LABYRINTH_VERTEX_EXTRA)
    half2 extra       : TEXCOORD6;
#endif

    float4 positionCS : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings LabyrinthForwardVertex(Attributes input)
{
    Varyings output = (Varyings)0;

    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
    half3 normalWS = TransformObjectToWorldNormal(input.normalOS);

    output.positionWS = vertexInput.positionWS;
    output.normalWS = normalWS;
    output.color = input.color;
#if defined(LABYRINTH_VERTEX_EXTRA)
    output.extra = input.extra;
#endif

    // The last argument is only read with Adaptive Probe Volumes, which these shaders do not compile.
    OUTPUT_SH4(vertexInput.positionWS, normalWS, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);

#ifdef _ADDITIONAL_LIGHTS_VERTEX
    output.vertexLight = VertexLighting(vertexInput.positionWS, normalWS);
#endif

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    output.shadowCoord = GetShadowCoord(vertexInput);
#endif

    output.positionCS = vertexInput.positionCS;
    return output;
}

void LabyrinthForwardFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    LabyrinthSurfaceInput surfaceInput;
    surfaceInput.positionWS = input.positionWS;
    surfaceInput.normalWS = normalize(input.normalWS);
    surfaceInput.color = input.color;
#if defined(LABYRINTH_VERTEX_EXTRA)
    surfaceInput.extra = input.extra;
#else
    surfaceInput.extra = half2(0.0, 0.0);
#endif
    surfaceInput.viewDistance = distance(GetCameraPositionWS(), input.positionWS);

    LabyrinthSurfaceOutput surface = LabyrinthEvaluateSurface(surfaceInput);

    SurfaceData surfaceData = (SurfaceData)0;
    surfaceData.albedo = surface.albedo;
    surfaceData.metallic = 0.0;
    surfaceData.specular = half3(0.0, 0.0, 0.0);
    surfaceData.smoothness = surface.smoothness;
    surfaceData.normalTS = surface.normalTS;
    surfaceData.occlusion = surface.occlusion;
    surfaceData.emission = half3(0.0, 0.0, 0.0);
    surfaceData.alpha = 1.0;
    surfaceData.clearCoatMask = 0.0;
    surfaceData.clearCoatSmoothness = 0.0;

    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
#if defined(DEBUG_DISPLAY)
    inputData.positionCS = input.positionCS;
#endif

    half3x3 tangentToWorld = half3x3(surface.tangentWS, surface.bitangentWS, surfaceInput.normalWS);
    inputData.tangentToWorld = tangentToWorld;
    inputData.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(surface.normalTS, tangentToWorld));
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

    // URP takes min(SSAO, occlusion). The sky occlusion from the vertex data is a much larger
    // effect than SSAO and would hide it, so the three are multiplied here; the product is
    // never above the SSAO value, so URP's min() then keeps it unchanged.
    AmbientOcclusionFactor screenSpaceOcclusion = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
    surfaceData.occlusion = screenSpaceOcclusion.indirectAmbientOcclusion * surfaceData.occlusion * surface.skyOcclusion;

    half4 color = UniversalFragmentPBR(inputData, surfaceData);
    outColor = half4(color.rgb, 1.0);

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
