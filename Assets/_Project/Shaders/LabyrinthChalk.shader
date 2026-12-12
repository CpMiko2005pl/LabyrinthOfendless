// Labyrinth/Chalk: the marks the player draws on the walls with chalk (Scripts/Items/ChalkWall.cs).
//
// Each mark is a quad a few millimetres off the wall, cut from the mark atlas T_ChalkMarks
// (4 x 2 tiles, white, the shape in alpha). The chalk is lit as the wall under it is: the sun
// or the moon with its shadows, every fire, torch and flare in reach, the sky. Chalk sits only
// on the tooth of the stone, so the world noise eats into the stroke; wet chalk darkens and
// soaks into the stone, and the fog covers it like the wall behind (LabyrinthApplyFog).
//
// Per vertex: UV0 the atlas UV, colour a the strength of the mark, colour r a random value
// per mark (shifts the grain).

Shader "Labyrinth/Chalk"
{
    Properties
    {
        _MainTex("Mark atlas (alpha)", 2D) = "white" {}
        _ChalkColor("Chalk colour", Color) = (0.86, 0.85, 0.82, 1)
        _Grain("Grain: how much the stone's tooth breaks the stroke", Range(0, 1)) = 0.55
        _GrainScale("Grain scale, per metre", Float) = 23
        _Smoothness("Smoothness", Range(0, 1)) = 0.08
        _WetFade("How far rain washes the chalk out", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-100"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ChalkForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ChalkVertex
            #pragma fragment ChalkFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Include/LabyrinthCommon.hlsl"
            #include "Include/LabyrinthFog.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _ChalkColor;
                half _Grain;
                float _GrainScale;
                half _Smoothness;
                half _WetFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS    : TEXCOORD2;
                half4 color       : TEXCOORD3;
            };

            Varyings ChalkVertex(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 ChalkFragment(Varyings input) : SV_Target
            {
                half shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                clip(shape - 0.01);

                // The tooth of the stone: chalk catches on the high points and skips the pits.
                float3 pattern = LabyrinthPatternPosition(input.positionWS) + input.color.r * 17.0;
                half3 normalWS = normalize(input.normalWS);
                float2 grainUV = (abs(normalWS.x) > abs(normalWS.z) ? pattern.zy : pattern.xy) * _GrainScale;
                half4 fine = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, grainUV);
                half4 coarse = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, grainUV * 0.23 + 0.37);
                half tooth = saturate(fine.g * 0.7 + coarse.b * 0.5 - 0.1);
                half grain = lerp(1.0, saturate(tooth * 1.8 - 0.25), _Grain);

                half wetness = saturate(_LabyrinthWetness);
                half alpha = shape * grain * input.color.a * lerp(1.0, 1.0 - _WetFade, wetness);
                half3 albedo = _ChalkColor.rgb * lerp(1.0, 0.72, wetness);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1.0, 1.0, 1.0, 1.0);
                inputData.bakedGI = SampleSH(normalWS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0;
                surfaceData.smoothness = lerp(_Smoothness, 0.35, wetness);
                surfaceData.normalTS = half3(0.0, 0.0, 1.0);
                surfaceData.occlusion = 1.0;
                surfaceData.alpha = alpha;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = LabyrinthApplyFog(color.rgb, input.positionWS);
                return half4(color.rgb, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
