// Still water: the basin of a cistern and the standing water of the marshes. A flat sheet
// whose look comes from scanned textures the world hands to every water surface as globals
// (WorldWaterLook, Scripts/Maze/Runtime):
//   - fine ripples from two water normal maps drifting across each other, rougher in the wind
//     (_LabyrinthWind) and broken by rain rings (an atlas of 30 frames) while it rains;
//   - the sky in it (the reflection cubemap the atmosphere sets), but near a wall the dark
//     wall instead, so a flooded corridor has dark edges and a bright middle;
//   - a sharp glint of the sun or moon and of every point and spot light (fires, torches,
//     the flashlight) through the Forward+ light loop;
//   - the bottom showing through the first centimetres, murky green-brown below; how much
//     water the line of sight crosses is read from the depth buffer;
//   - a thin bright wet line where the water meets the ground;
//   - duckweed and fallen leaves floating where the mesh says things gather.
// It fogs itself at the end, as every transparent surface must (Include/LabyrinthFog.hlsl).
//
// Vertex colour: r = sky openness of the ground below, g = nearness of a wall (1 at its
// foot, 0 two and a half metres away or more), b = how much floating debris gathers here
// (0 none), a = 1. The cistern water writes g = b = 0: no wall darkening, nothing floats.
Shader "Labyrinth/Water"
{
    Properties
    {
        _DeepColor("Colour of deep water", Color) = (0.028, 0.037, 0.032, 1)
        _ShallowColor("Colour of shallow water", Color) = (0.09, 0.11, 0.07, 1)
        _Opacity("Opacity of deep water seen from above", Range(0, 1)) = 0.97
        _Absorption("Opacity gained per metre of water crossed", Range(0, 40)) = 3.5
        _Smoothness("Smoothness", Range(0, 1)) = 0.93
        _ReflectionStrength("Sky reflection", Range(0, 2)) = 0.6
        _RippleScale("Metres per tile of the fine ripples", Range(0.2, 10)) = 2.2
        _RippleStrength("Ripple strength", Range(0, 2)) = 0.35
        _SpecularStrength("Sun glint", Range(0, 8)) = 3.0
        _LightGlint("Glint of fires, torches and the flashlight", Range(0, 8)) = 2.0
        _SoftDepth("Depth over which it fades where something stands in it (m)", Range(0.005, 1)) = 0.03
        _SkyOcclusionFloor("Reflection left where the walls hide the sky", Range(0, 1)) = 0.25

        [Header(Walls in the water)]
        _WallColor("Colour of the walls mirrored in it (times the sky light)", Color) = (0.30, 0.31, 0.27, 1)
        _WallReflection("How much of the reflection a wall takes at its foot", Range(0, 1)) = 0.9

        [Header(Shore)]
        _ShoreLine("Brightness of the wet line along the shore", Range(0, 3)) = 0.8
        _ShoreWidth("Water depth over which that line lies (m)", Range(0.002, 0.1)) = 0.018

        [Header(Rain)]
        _RainRings("Strength of the rain rings", Range(0, 3)) = 1.0
        _RainRingTile("Metres per tile of the rain rings", Range(0.2, 4)) = 0.8

        [Header(Floating debris)]
        _DuckweedAmount("Duckweed", Range(0, 1)) = 1.0
        _DuckweedTile("Metres per tile of the duckweed", Range(0.1, 4)) = 0.55
        _DuckweedColor("Tint of the duckweed", Color) = (0.85, 1.0, 0.45, 1)
        _LeavesAmount("Fallen leaves", Range(0, 1)) = 1.0
        _LeavesTile("Metres per tile of the leaves", Range(0.2, 6)) = 1.7
        _LeavesColor("Tint of the leaves (wet and old)", Color) = (0.66, 0.58, 0.48, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-50"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Water"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Include/LabyrinthFog.hlsl"
            #include "Include/LabyrinthWind.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _WallColor;
                half4 _DuckweedColor;
                half4 _LeavesColor;
                half _Opacity;
                half _Absorption;
                half _Smoothness;
                half _ReflectionStrength;
                half _RippleScale;
                half _RippleStrength;
                half _SpecularStrength;
                half _LightGlint;
                half _SoftDepth;
                half _SkyOcclusionFloor;
                half _WallReflection;
                half _ShoreLine;
                half _ShoreWidth;
                half _RainRings;
                half _RainRingTile;
                half _DuckweedAmount;
                half _DuckweedTile;
                half _LeavesAmount;
                half _LeavesTile;
            CBUFFER_END

            // Globals set by WorldWaterLook. _LabyrinthWaterState: x = rain on the water 0..1,
            // y = frame clock of the rain rings (0..30), z = 1 when the textures are bound.
            TEXTURE2D(_LabyrinthWaterRipplesA);
            TEXTURE2D(_LabyrinthWaterRipplesB);
            TEXTURE2D(_LabyrinthWaterRain);
            TEXTURE2D(_LabyrinthWaterDuckweed);
            TEXTURE2D(_LabyrinthWaterLeaves);
            float4 _LabyrinthWaterState;

            #define RAIN_ATLAS_COLUMNS 8.0
            #define RAIN_ATLAS_ROWS 4.0
            #define RAIN_ATLAS_FRAMES 30.0

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 tangentOS  : TANGENT;
                half4 color       : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half4 color       : TEXCOORD1;
                float eyeDepth    : TEXCOORD2;
                half2 axis        : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings WaterVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.eyeDepth = -TransformWorldToView(positionWS).z;
                output.color = input.color;
                // The marsh water's tangent lies along its corridor (zero in a junction or a
                // chamber); other meshes give whatever they have, which only matters near walls.
                output.axis = TransformObjectToWorldDir(input.tangentOS.xyz, false).xz;
                return output;
            }

            // Slope (d/dx, d/dz) of the surface from one tangent-space normal map read in the
            // xz plane (u along x, v along z).
            half2 SlopeOf(half3 normalTS)
            {
                return normalTS.xy / max(normalTS.z, 0.2);
            }

            // One layer of rain rings: a frame of the atlas picked by the clock, in a tile of
            // the surface. Derivatives come from the continuous coordinates, so the tile edges
            // do not drop to the smallest mip.
            half2 RainSlope(float2 uv, float frame)
            {
                float2 cell = frac(uv);
                float index = fmod(floor(frame), RAIN_ATLAS_FRAMES);
                float column = fmod(index, RAIN_ATLAS_COLUMNS);
                float row = floor(index / RAIN_ATLAS_COLUMNS);
                float2 atlasUV = float2((column + cell.x) / RAIN_ATLAS_COLUMNS, 1.0 - (row + 1.0 - cell.y) / RAIN_ATLAS_ROWS);
                float2 scale = float2(1.0 / RAIN_ATLAS_COLUMNS, 1.0 / RAIN_ATLAS_ROWS);
                half3 texel = SAMPLE_TEXTURE2D_GRAD(_LabyrinthWaterRain, sampler_LinearRepeat, atlasUV, ddx(uv) * scale, ddy(uv) * scale).rgb;
                return (texel.rg * 2.0 - 1.0);
            }

            half4 WaterFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 positionWS = input.positionWS;
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float2 place = LabyrinthPatternPosition(positionWS).xz;
                half openness = input.color.r;
                half nearWall = input.color.g;
                half gather = input.color.b;
                bool textured = _LabyrinthWaterState.z > 0.5;
                half rain = _LabyrinthWaterState.x;

                // ---------------------------------------------------------------------------
                // The surface: two layers of scanned ripples drift across each other, the wind
                // and its gusts make them rougher, rain makes rings.
                // ---------------------------------------------------------------------------
                float2 wind = _LabyrinthWind.xz;
                half power = saturate(LabyrinthWindPower(LabyrinthWindSpace(positionWS)));
                float time = _Time.y;
                half2 slope = half2(0.0, 0.0);
                if (textured)
                {
                    float tile = max(_RippleScale, 0.05);
                    float2 uvA = place / tile + wind * (_LabyrinthWindPhase.x * 0.012) + float2(time * 0.011, time * 0.007);
                    float2 rotated = float2(place.x * 0.8 - place.y * 0.6, place.x * 0.6 + place.y * 0.8);
                    float2 uvB = rotated / (tile * 2.6) + wind * (_LabyrinthWindPhase.x * 0.02) - float2(time * 0.006, time * 0.009);
                    half3 normalA = UnpackNormal(SAMPLE_TEXTURE2D(_LabyrinthWaterRipplesA, sampler_LinearRepeat, uvA));
                    half3 normalB = UnpackNormal(SAMPLE_TEXTURE2D(_LabyrinthWaterRipplesB, sampler_LinearRepeat, uvB));
                    half rough = _RippleStrength * (0.35 + 1.1 * power + 0.6 * rain);
                    slope = (SlopeOf(normalA) * 0.55 + SlopeOf(normalB) * (0.25 + 0.5 * power)) * rough;

                    UNITY_BRANCH
                    if (rain > 0.01)
                    {
                        float frame = _LabyrinthWaterState.y;
                        float2 uvRain = place / max(_RainRingTile, 0.05);
                        half2 rings = RainSlope(uvRain, frame) * saturate(rain * 2.5);
                        rings += RainSlope(uvRain * 1.37 + float2(0.37, 0.61), frame + 15.0) * saturate(rain * 2.5 - 1.0);
                        slope += rings * _RainRings;
                    }
                }
                else
                {
                    // Without the textures (a scene with no world): a calm, flat sheet.
                    slope = half2(0.0, 0.0);
                }

                half3 normalWS = normalize(half3(slope.x, 1.0, slope.y));
                half NdotV = saturate(dot(normalWS, viewDirWS));
                // Schlick with a little more at middle angles than clean water has: the film of
                // silt and the fine ripples smaller than the normal maps scatter the sky in.
                half grazing = 1.0 - NdotV;
                half grazing2 = grazing * grazing;
                half fresnel = 0.04 + 0.96 * grazing2 * grazing2;

                // ---------------------------------------------------------------------------
                // What the water mirrors. The walls stand above it up to a horizon: low in
                // the middle of a chamber, higher in a corridor, nearly overhead at a wall's
                // foot. A reflected ray above it sees the sky, one below it the dark wall, and
                // the ripples move the ray across that line, so the surface shows a broken,
                // shifting edge of light and dark: what makes a flooded alley read as water.
                // The sky is read from the cubemap straight (the Forward+ probe path would
                // skip the atmosphere's sky here).
                // ---------------------------------------------------------------------------
                half skyShare = lerp(_SkyOcclusionFloor, 1.0, saturate(openness * 1.4));
                half3 reflectVector = reflect(-viewDirWS, normalWS);
                half3 sky = GlossyEnvironmentReflection(reflectVector, 1.0 - _Smoothness, 1.0) * (_ReflectionStrength * skyShare);
                half3 skyLight = SampleSH(half3(0.0, 1.0, 0.0));
                half3 wall = _WallColor.rgb * SampleSH(half3(-reflectVector.x, 0.0, -reflectVector.z)) * skyShare;
                // A ray along a corridor runs on between its walls into the fog, so only rays
                // across it meet the walls close by.
                half2 acrossXZ = reflectVector.xz * rsqrt(max(dot(reflectVector.xz, reflectVector.xz), 1e-4));
                half along = saturate(abs(dot(acrossXZ, input.axis)));
                half horizon = saturate(0.6 - openness) * 0.55;
                horizon = lerp(horizon, 0.85, smoothstep(0.15, 1.0, nearWall) * _WallReflection * (1.0 - 0.85 * along * along));
                half wallShare = 1.0 - smoothstep(horizon - 0.06, horizon + 0.06, reflectVector.y);
                half3 reflection = lerp(sky, wall, wallShare);

                // ---------------------------------------------------------------------------
                // How much water the line of sight crosses before it meets the bottom: the
                // depth buffer gives the distance along the camera axis, the view ray turns it
                // into a length. The water takes the light with that length.
                // ---------------------------------------------------------------------------
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float thickness = max(sceneDepth - input.eyeDepth, 0.0);
                float rayScale = distance(GetCameraPositionWS(), positionWS) / max(input.eyeDepth, 0.001);
                float path = thickness * rayScale;
                float verticalDepth = path * saturate(viewDirWS.y);
                half murk = 1.0 - exp(-_Absorption * path);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(positionWS));
                half sunShadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // The murky body of the water: lit by the sky and a little by the sun through it.
                half3 bodyLight = skyLight * skyShare + mainLight.color * (sunShadow * 0.25 * saturate(mainLight.direction.y));
                half3 body = lerp(_ShallowColor.rgb, _DeepColor.rgb, murk) * bodyLight;

                // Glints: the sun or the moon, sharp, with a soft sheen around it.
                half3 halfDir = normalize(mainLight.direction + viewDirWS);
                half NdotH = saturate(dot(normalWS, halfDir));
                half glint = (pow(NdotH, 900.0) * 1.0 + pow(NdotH, 90.0) * 0.06) * _SpecularStrength;
                half3 specular = mainLight.color * (glint * sunShadow);

                // Fires, torches and the flashlight: every point and spot light in reach glints
                // on the ripples and lights what floats on the water.
                half3 localDiffuse = half3(0.0, 0.0, 0.0);
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalizedScreenSpaceUV = screenUV;
                half4 shadowMask = half4(1.0, 1.0, 1.0, 1.0);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light local = GetAdditionalLight(lightIndex, positionWS, shadowMask);
                    half3 localColor = local.color * (local.distanceAttenuation * local.shadowAttenuation);
                    half3 localHalf = normalize(local.direction + viewDirWS);
                    half localNdotH = saturate(dot(normalWS, localHalf));
                    specular += localColor * ((pow(localNdotH, 400.0) + pow(localNdotH, 40.0) * 0.05) * _LightGlint);
                    localDiffuse += localColor * saturate(local.direction.y);
                LIGHT_LOOP_END
            #endif

                half3 color = lerp(body, reflection, fresnel) + specular;

                // A mirror at a glancing angle; from above clear where it is shallow and
                // closed where it is deep.
                half alpha = lerp(murk * _Opacity, 1.0, fresnel) * input.color.a;

                // The wet line at the shore: just inside the edge, where the water is a few
                // millimetres deep, it catches the sky.
                half shore = saturate(verticalDepth / max(_ShoreWidth, 0.001));
                half shoreLine = shore * (1.0 - shore) * 4.0 * _ShoreLine;
                shoreLine *= saturate(1.0 - path * 0.4);
                color += (skyLight * skyShare * 0.6 + specular * 0.5) * shoreLine;
                alpha = max(alpha, saturate(shoreLine) * 0.7);

                // ---------------------------------------------------------------------------
                // Duckweed and fallen leaves where the water carries them: along the walls, in
                // dead ends and among the reeds. Sparse elsewhere. They drift with the wind.
                // ---------------------------------------------------------------------------
                half cover = 0.0;
                half3 debris = half3(0.0, 0.0, 0.0);
                UNITY_BRANCH
                if (textured && gather > 0.004)
                {
                    float2 drift = wind * (_LabyrinthWindPhase.x * 0.004);
                    half4 patches = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, place / 13.0 + float2(0.31, 0.77));
                    half4 duck = SAMPLE_TEXTURE2D(_LabyrinthWaterDuckweed, sampler_LinearRepeat, (place + drift) / _DuckweedTile);
                    half4 leaf = SAMPLE_TEXTURE2D(_LabyrinthWaterLeaves, sampler_LinearRepeat, (place + drift * 1.6) / _LeavesTile + float2(0.13, 0.57));

                    // Mats of duckweed whose edges break up: at the rim of a patch only the
                    // densest clusters of fronds show.
                    half patch = saturate((gather * 1.3 - 0.55 + (patches.g - 0.5) * 1.0) * 2.2) * _DuckweedAmount;
                    half duckCover = saturate((duck.a - 1.0 + patch * 1.1) * 3.5);
                    half leafCover = leaf.a * saturate(gather * 1.1 + (patches.b - 0.5) * 0.8) * _LeavesAmount;
                    leafCover = saturate(leafCover * 1.5);

                    half3 duckAlbedo = duck.rgb * _DuckweedColor.rgb;
                    half3 leafAlbedo = leaf.rgb * _LeavesColor.rgb;
                    half3 albedo = lerp(duckAlbedo, leafAlbedo, leafCover);
                    cover = leafCover + duckCover * (1.0 - leafCover);

                    // Flat, wet and matt, lit like the ground around.
                    half3 light = skyLight * skyShare + mainLight.color * (sunShadow * saturate(mainLight.direction.y)) + localDiffuse;
                    debris = albedo * light;
                    // A wet sheen on the floating leaves.
                    debris += specular * 0.15;
                }

                // Things standing in the water break the surface: a thin line fades it out.
                half contact = saturate(thickness / _SoftDepth);
                alpha *= contact;
                cover *= contact;

                // Debris floats on top and is opaque: compose it over the water here.
                half outAlpha = alpha + cover * (1.0 - alpha);
                color = (color * alpha * (1.0 - cover) + debris * cover) / max(outAlpha, 1e-4);

                color = LabyrinthApplyFog(color, positionWS);
                return half4(color, saturate(outAlpha));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
