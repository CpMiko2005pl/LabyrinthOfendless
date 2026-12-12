// Still, dark water of a cistern: a flat sheet a few centimetres above the floor. It mirrors
// the sky (the sky reflection cubemap the atmosphere sets as the environment reflection),
// shows its colour more when seen from above than at a glancing angle, ripples with the world
// wind (_LabyrinthWind, _LabyrinthWindPhase) and catches the sun or moon. It fades out
// where it meets the shore (vertex alpha) and where it meets anything standing in it (depth),
// and fogs itself at the end, as every transparent surface must (Include/LabyrinthFog.hlsl).
//
// Vertex colour (WaterMeshBuilder): r = sky openness of the ground below, a = shore fade,
// 0 at the edge of the water and 1 a little way in.
Shader "Labyrinth/Water"
{
    Properties
    {
        _DeepColor("Colour seen from above", Color) = (0.035, 0.045, 0.04, 1)
        _Opacity("Opacity seen from above", Range(0, 1)) = 0.78
        _Smoothness("Smoothness", Range(0, 1)) = 0.93
        _ReflectionStrength("Sky reflection", Range(0, 2)) = 0.6
        _RippleScale("Ripple size (m)", Range(0.2, 10)) = 2.2
        _RippleStrength("Ripple strength", Range(0, 2)) = 0.35
        _SpecularStrength("Sun glint", Range(0, 8)) = 3.0
        _SoftDepth("Depth over which it fades where something stands in it (m)", Range(0.01, 1)) = 0.12
        _SkyOcclusionFloor("Reflection left where the walls hide the sky", Range(0, 1)) = 0.25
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Include/LabyrinthFog.hlsl"
            #include "Include/LabyrinthWind.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half _Opacity;
                half _Smoothness;
                half _ReflectionStrength;
                half _RippleScale;
                half _RippleStrength;
                half _SpecularStrength;
                half _SoftDepth;
                half _SkyOcclusionFloor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half4 color       : TEXCOORD1;
                float eyeDepth    : TEXCOORD2;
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
                return output;
            }

            // Slope (d/dx, d/dz) of one layer of ripples read from the world noise.
            float2 RippleSlope(float2 uv, float channelMix)
            {
                const float step = 0.01;
                half4 centre = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, uv);
                half4 east = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, uv + float2(step, 0.0));
                half4 north = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, uv + float2(0.0, step));
                half h = lerp(centre.g, centre.b, channelMix);
                half hx = lerp(east.g, east.b, channelMix);
                half hz = lerp(north.g, north.b, channelMix);
                return float2(hx - h, hz - h) / step;
            }

            half4 WaterFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 positionWS = input.positionWS;
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

                // Two layers of ripples drift downwind at different speeds; the wind's
                // strength and gusts decide how rough the surface is.
                float2 wind = _LabyrinthWind.xz;
                float2 across = float2(-wind.y, wind.x);
                float2 baseUV = LabyrinthPatternPosition(positionWS).xz / (_RippleScale * 24.0);
                float2 uvA = baseUV + wind * (_LabyrinthWindPhase.x * 0.0035);
                float2 uvB = baseUV * 2.3 + across * (_LabyrinthWindPhase.y * 0.0021) + wind * (_LabyrinthWindPhase.x * 0.006);
                half power = LabyrinthWindPower(LabyrinthWindSpace(positionWS));
                float2 slope = RippleSlope(uvA, 0.0) * 0.6 + RippleSlope(uvB, 1.0) * 0.4;
                slope *= _RippleStrength * (0.15 + 0.85 * saturate(power)) / (_RippleScale * 24.0);
                half3 normalWS = normalize(half3(-slope.x, 1.0, -slope.y));

                half NdotV = saturate(dot(normalWS, viewDirWS));
                half fresnel = 0.02 + 0.98 * pow(1.0 - NdotV, 5.0);

                // The sky, as much of it as the walls let the water see.
                half openness = input.color.r;
                half skyShare = lerp(_SkyOcclusionFloor, 1.0, openness);
                half3 reflectVector = reflect(-viewDirWS, normalWS);
                half3 reflection = GlossyEnvironmentReflection(reflectVector, positionWS, 1.0 - _Smoothness, 1.0, screenUV)
                    * _ReflectionStrength * skyShare;

                // What little light the dark body of the water sends back.
                half3 body = _DeepColor.rgb * SampleSH(half3(0.0, 1.0, 0.0)) * skyShare;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(positionWS));
                half3 halfDir = normalize(mainLight.direction + viewDirWS);
                half glint = pow(saturate(dot(normalWS, halfDir)), 600.0) * _SpecularStrength;
                half3 specular = mainLight.color * (glint * mainLight.shadowAttenuation * mainLight.distanceAttenuation);

                half3 color = lerp(body, reflection, fresnel) + specular;

                // Opaque at a glancing angle, partly clear from above; faded at the shore and
                // where a stone or a boot stands in it.
                half alpha = lerp(_Opacity, 1.0, fresnel) * input.color.a;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                alpha *= saturate((sceneDepth - input.eyeDepth) / _SoftDepth);

                color = LabyrinthApplyFog(color, positionWS);
                return half4(color, saturate(alpha));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
