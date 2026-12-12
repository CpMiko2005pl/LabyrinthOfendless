#ifndef LABYRINTH_PROP_FORWARD_PASS_INCLUDED
#define LABYRINTH_PROP_FORWARD_PASS_INCLUDED

// The lit pass of Labyrinth/Prop: a scanned model with its own UVs and textures, graded to
// the cold palette of the walls, darkened and glossed by the world wetness, with moss on
// what faces up. Modelled on URP 17.3 LitForwardPass.hlsl like the wall and ground pass,
// without lightmaps and without URP's fog (the labyrinth's fog pass fogs opaque pixels).
//
// Per renderer the prop system packs three bytes into Renderer.SetShaderUserValue
// (PropShading.Pack): bits 0-7 sky openness where the prop stands, 8-15 a random brightness
// variation, 16-23 a moss bias, bit 24 burning (the material's glow shows); bit 31 marks the
// value as set. Unset means open sky.
//
// With _RUBBLE the material draws the merged fallen masonry (RubbleMeshBuilder): no UVs, the
// walls' rock scan projected from the world on three axes and blended by the normal, and the
// per-block data in the vertex colour instead of the user value: r baked occlusion, g
// convexity (worn arrises), b sky openness, a a random value per block. Moss gathers in the
// crevices, at the foot and on the sheltered side rather than capping the top.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "LabyrinthCommon.hlsl"
#include "LabyrinthFog.hlsl"

struct PropAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 uv         : TEXCOORD0;
#if defined(_RUBBLE)
    half4 color       : COLOR;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct PropVaryings
{
    float2 uv         : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3 normalWS    : TEXCOORD2;
    half4 tangentWS   : TEXCOORD3;

#ifdef _ADDITIONAL_LIGHTS_VERTEX
    half3 vertexLight : TEXCOORD4;
#endif

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord : TEXCOORD5;
#endif

    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 6);

#if defined(_RUBBLE)
    half4 color       : TEXCOORD8;
#endif

    float4 positionCS : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

// x: sky openness, y: variation, z: moss bias, each 0..1.
half3 LabyrinthPropUserValues()
{
    uint packed = unity_RendererUserValue;
    if ((packed & 0x80000000u) == 0u)
    {
        return half3(1.0, 0.5, 0.5);
    }

    return half3(packed & 0xFFu, (packed >> 8) & 0xFFu, (packed >> 16) & 0xFFu) / 255.0;
}

// 1 while the prop burns: lamp glass lit from inside, embers in the wrapped head of a torch.
half LabyrinthPropBurning()
{
    uint packed = unity_RendererUserValue;
    return (packed & 0x81000000u) == 0x81000000u ? 1.0 : 0.0;
}

// What a burning prop gives off. The embers creep through the world noise and breathe with
// a slow flicker, so two torches never glow alike.
half3 LabyrinthPropGlow(float3 patternWS, half3 albedo)
{
    half burning = LabyrinthPropBurning();
    if (burning <= 0.0 || max(_GlowColor.r, max(_GlowColor.g, _GlowColor.b)) <= 0.0)
    {
        return half3(0.0, 0.0, 0.0);
    }

    float time = _Time.y;
    half4 fine = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, patternWS.xz * 1.9 + patternWS.y * 2.7 + float2(time * 0.031, -time * 0.047));
    half4 slow = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, float2(patternWS.x * 0.07 + time * 0.11, patternWS.z * 0.07));
    half embers = saturate((fine.g * 0.7 + fine.b * 0.3 - 0.42) * 3.2);
    embers *= embers * saturate(1.15 - Luminance(albedo) * 3.0);
    half pattern = lerp(1.0, embers, _GlowPattern);
    half flicker = 0.7 + 0.3 * slow.a;
    return _GlowColor.rgb * (pattern * flicker * burning);
}

#if defined(_RUBBLE)
struct LabyrinthRubbleSurface
{
    half3 albedo;
    half3 normalWS;
    half3 mask;
};

// Three planar reads of each map, blended by the normal (whiteout blend of the normals).
// The random value of the block shifts its pattern, so neighbouring blocks never share one.
LabyrinthRubbleSurface LabyrinthRubbleSample(float3 positionWS, half3 normalWS, half offset)
{
    float3 p = LabyrinthPatternPosition(positionWS) / max(_TriplanarTile, 0.1) + offset * float3(7.31, 3.17, 5.53);
    half3 w = abs(normalWS);
    w = w * w;
    w = w * w;
    w /= max(w.x + w.y + w.z, 1e-4);

    float2 uvX = p.zy;
    float2 uvY = p.xz;
    float2 uvZ = p.xy;
    half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX).rgb * w.x
        + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY).rgb * w.y
        + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ).rgb * w.z;
    half3 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, uvX).rgb * w.x
        + SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, uvY).rgb * w.y
        + SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, uvZ).rgb * w.z;
    half3 nX = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_BaseMap, uvX), _NormalStrength);
    half3 nY = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_BaseMap, uvY), _NormalStrength);
    half3 nZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_BaseMap, uvZ), _NormalStrength);
    nX = half3(nX.xy + normalWS.zy, abs(nX.z) * normalWS.x);
    nY = half3(nY.xy + normalWS.xz, abs(nY.z) * normalWS.y);
    nZ = half3(nZ.xy + normalWS.xy, abs(nZ.z) * normalWS.z);

    LabyrinthRubbleSurface surface;
    surface.albedo = albedo;
    surface.mask = mask;
    surface.normalWS = normalize(nX.zyx * w.x + nY.xzy * w.y + nZ.xyz * w.z);
    return surface;
}
#endif

PropVaryings LabyrinthPropVertex(PropAttributes input)
{
    PropVaryings output = (PropVaryings)0;

    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

    output.uv = input.uv;
#if defined(_RUBBLE)
    output.color = input.color;
#endif
    output.positionWS = vertexInput.positionWS;
    output.normalWS = normalInput.normalWS;
    real sign = input.tangentOS.w * GetOddNegativeScale();
    output.tangentWS = half4(normalInput.tangentWS.xyz, sign);

    OUTPUT_SH4(vertexInput.positionWS, output.normalWS, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);

#ifdef _ADDITIONAL_LIGHTS_VERTEX
    output.vertexLight = VertexLighting(vertexInput.positionWS, output.normalWS);
#endif

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    output.shadowCoord = GetShadowCoord(vertexInput);
#endif

    output.positionCS = vertexInput.positionCS;
    return output;
}

void LabyrinthPropFragment(
    PropVaryings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half wetness = saturate(_LabyrinthWetness);
    half heightAboveGround = max(input.positionWS.y, 0.0);
    half nearGround = saturate(1.0 - heightAboveGround / 0.35);
    float3 patternWS = LabyrinthPatternPosition(input.positionWS);

#if defined(_RUBBLE)
    half4 block = input.color;
    half openness = block.b;
    half3 geometricNormal = normalize(input.normalWS);
    LabyrinthRubbleSurface rubble = LabyrinthRubbleSample(input.positionWS, geometricNormal, block.a);
    half3 mask = rubble.mask;   // r occlusion, g roughness, b height
    half3 detailNormal = rubble.normalWS;

    // Any frame around the normal will do: the normal is already in world space.
    half3 tangentWS = normalize(cross(geometricNormal, abs(geometricNormal.y) < 0.99 ? half3(0.0, 1.0, 0.0) : half3(1.0, 0.0, 0.0)));
    half3 bitangentWS = cross(geometricNormal, tangentWS);
    half3x3 tangentToWorld = half3x3(tangentWS, bitangentWS, geometricNormal);
    half3 normalTS = half3(dot(detailNormal, tangentWS), dot(detailNormal, bitangentWS), dot(detailNormal, geometricNormal));

    half3 albedo = LabyrinthGrade(rubble.albedo, _Calibration.x, _Tint.rgb, _Saturation);
    albedo *= lerp(1.0 - _Variation, 1.0 + _Variation, block.a);

    // Worn arrises are paler and cleaner; the crevices darker.
    half wear = saturate((block.g - 0.58) * 3.0);
    albedo *= 1.0 + 0.3 * wear;

    // Moss where water stays and the sun does not reach: in the crevices and the crack of a
    // split block, along the foot, under overhangs and on the side turned from the south;
    // only a little on the open top.
    half4 noise = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, patternWS.xz / 9.0 + patternWS.y * 0.05);
    half cavity = 1.0 - block.r;
    half sideways = 1.0 - abs(detailNormal.y);
    // Turned from the noon sun (DayCycle: azimuth 155 degrees).
    half shaded = saturate(dot(detailNormal.xz, half2(-0.42, 0.91))) * sideways;
    half underside = saturate(-detailNormal.y);
    half facingUp = saturate(detailNormal.y);
    half mossPotential = (cavity * 1.6 + shaded * 0.55 + nearGround * 0.65 + underside * 0.4 + (1.0 - openness) * 0.35 + facingUp * 0.1)
        * _MossAmount * lerp(0.85, 1.2, wetness) * lerp(1.0, 0.6, saturate(_LabyrinthDryness));
    half patches = noise.g * 0.55 + noise.b * 0.25 + block.a * 0.3;
    half moss = saturate((mossPotential * (0.4 + patches) - 0.5) * 2.5);
    moss = saturate((moss - mask.b * 0.4) * 1.7) * (1.0 - wear * 0.8);
    half3 mossScan = SAMPLE_TEXTURE2D(_MossMap, sampler_BaseMap, patternWS.xz / 1.5 + patternWS.y * 0.37).rgb;
    half3 mossAlbedo = LabyrinthDryMoss(LabyrinthGradeColored(mossScan, _MossAverage.rgb, _MossColor.rgb, 0.7));
    half stain = saturate(mossPotential * 1.2) * 0.3;
    albedo = lerp(albedo, albedo * lerp(half3(0.78, 0.95, 0.66), half3(0.9, 0.86, 0.78), saturate(_LabyrinthDryness)), stain);
    albedo = lerp(albedo, mossAlbedo, moss);
    mask.r *= lerp(0.35, 1.0, block.r);
#else
    half3 user = LabyrinthPropUserValues();
    half openness = user.x;

    half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
    half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_BaseMap, input.uv), _NormalStrength);
    half3 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, input.uv).rgb;

    albedo = LabyrinthGrade(albedo, _Calibration.x, _Tint.rgb, _Saturation);
    albedo *= lerp(1.0 - _Variation, 1.0 + _Variation, user.y);

    half3 geometricNormal = normalize(input.normalWS);
    half sgn = input.tangentWS.w;
    half3 tangentWS = normalize(input.tangentWS.xyz);
    half3 bitangentWS = sgn * cross(geometricNormal, tangentWS);
    half3x3 tangentToWorld = half3x3(tangentWS, bitangentWS, geometricNormal);
    half3 detailNormal = normalize(TransformTangentToWorld(normalTS, tangentToWorld));

    // Moss and green stain on whatever faces the sky, in patches of the world noise; the
    // noise is read in world space, so a row of props does not repeat one pattern.
    half4 noise = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, patternWS.xz / 9.0 + patternWS.y * 0.05);
    half facingUp = saturate((detailNormal.y * 0.6 + geometricNormal.y * 0.4 - 0.2) / 0.55);
    half patches = noise.g * 0.55 + noise.b * 0.25 + user.z * 0.4;
    half mossPotential = (facingUp * (0.55 + 0.45 * (1.0 - openness)) + nearGround * 0.35) * _MossAmount * lerp(0.85, 1.2, wetness)
        * lerp(1.0, 0.6, saturate(_LabyrinthDryness));
    half moss = saturate((mossPotential * (0.4 + patches) - 0.45) * 3.0);
    half3 mossAlbedo = LabyrinthDryMoss(_MossColor.rgb * lerp(0.7, 1.25, noise.b));
    half stain = saturate(mossPotential * 1.4) * 0.35;
    albedo = lerp(albedo, albedo * lerp(half3(0.78, 0.95, 0.66), half3(0.9, 0.86, 0.78), saturate(_LabyrinthDryness)), stain);
    albedo = lerp(albedo, mossAlbedo, moss);

    // Worn iron: rust from dark brown to orange in patches, and bare grey metal where the
    // surface is rounded (bars, rivets, the arrises of the straps), measured as the change of
    // the normal per metre between neighbouring pixels.
    half bare = 0.0;
    UNITY_BRANCH
    if (_Wear > 0.0)
    {
        half4 rustNoise = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, patternWS.xz * 0.9 + patternWS.yx * 0.7);
        half rustTone = saturate(rustNoise.r * 1.4 - 0.2);
        albedo *= lerp(half3(1.0, 1.0, 1.0), lerp(half3(0.72, 0.74, 0.78), half3(1.35, 1.0, 0.72), rustTone), _Wear);
        float curvature = length(fwidth(geometricNormal)) / max(length(fwidth(input.positionWS)), 1e-4);
        bare = saturate((curvature - 18.0) / 50.0) * saturate(rustNoise.g * 1.8 - 0.25) * _Wear * (1.0 - moss);
        bare = max(bare, mask.b * _Wear * 0.6);
        albedo = lerp(albedo, half3(0.46, 0.45, 0.43), bare);
    }
#endif

    half smoothness = (1.0 - mask.g) * _Smoothness;
    smoothness = lerp(smoothness, 0.08, moss);
#if defined(_RUBBLE)
    half metallic = 0.0;
#else
    // Rust is no metal: with wear set only the bare spots are.
    half metallic = lerp(mask.b, bare, step(0.001, _Wear)) * _Metallic * (1.0 - moss);
    smoothness = lerp(smoothness, 0.62, bare);
#endif

    // Water: a film everywhere in proportion to the world wetness, more at the foot where the
    // ground keeps it damp and in the shade. Porosity says how readily the material takes it.
    half wet = wetness * (0.75 + 0.25 * (1.0 - openness)) + nearGround * wetness * 0.4;
    wet = saturate(wet * _Porosity);
    LabyrinthApplyWetness(albedo, smoothness, normalTS, wet, lerp(_WetDarkening, 0.8, moss), lerp(_WetSmoothness, 0.4, moss), 0.3);

    half occlusion = lerp(1.0, mask.r, _OcclusionStrength);
    // The foot of a prop sits in its own contact shadow.
    occlusion *= lerp(0.65, 1.0, saturate(heightAboveGround / 0.25));
    half skyOcclusion = lerp(_SkyOcclusionFloor, 1.0, openness);

    SurfaceData surfaceData = (SurfaceData)0;
    surfaceData.albedo = albedo;
    surfaceData.metallic = metallic;
    surfaceData.specular = half3(0.0, 0.0, 0.0);
    surfaceData.smoothness = smoothness;
    surfaceData.normalTS = normalTS;
    surfaceData.occlusion = occlusion;
    surfaceData.emission = LabyrinthPropGlow(patternWS, albedo);
    surfaceData.alpha = 1.0;

    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
#if defined(DEBUG_DISPLAY)
    inputData.positionCS = input.positionCS;
#endif
    inputData.tangentToWorld = tangentToWorld;
    inputData.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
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

    // As in the world pass: SSAO, texture occlusion and sky occlusion are multiplied.
    AmbientOcclusionFactor screenSpaceOcclusion = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
    surfaceData.occlusion = screenSpaceOcclusion.indirectAmbientOcclusion * surfaceData.occlusion * skyOcclusion;

    half4 color = UniversalFragmentPBR(inputData, surfaceData);
    outColor = half4(color.rgb, 1.0);

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
