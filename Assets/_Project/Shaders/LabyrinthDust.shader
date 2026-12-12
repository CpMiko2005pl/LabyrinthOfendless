// Dust of a collapse: billboards of a ParticleSystem (Scripts/Barriers, BarrierCollapse) drawn
// from the Kenney smoke puffs. The particle system picks the puff (texture sheet animation,
// 2 x 2, one random cell per particle) and gives each particle its colour and fading alpha
// (COLOR). The puff is lit like a thin cloud (Include/LabyrinthWeather.hlsl: the sky from above,
// the sun or the moon, every torch and the flashlight in reach, forward scattering), its
// thick heart darker than its edge, softened where it meets the ground and the walls, faded
// right in front of the eye, and fogged with LabyrinthApplyFog. Premultiplied alpha.
Shader "Labyrinth/Dust"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Puffs", 2D) = "white" {}
        _DustColor("Albedo (rgb), self shadow (a)", Color) = (0.5, 0.47, 0.42, 0.45)
        _Softness("Fade into the ground and walls, m", Float) = 0.8
        _NearFade("Fade near the camera, m", Float) = 0.8
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "Dust"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DustVertex
            #pragma fragment DustFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Include/LabyrinthFog.hlsl"
            #include "Include/LabyrinthWeather.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _DustColor;
                half _Softness;
                half _NearFade;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4 color       : TEXCOORD2;
            };

            Varyings DustVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 DustFragment(Varyings input) : SV_Target
            {
                half4 puff = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half alpha = puff.a * input.color.a;
                clip(alpha - 0.002);

                // Soft where the puff passes through the ground, the rubble or a wall.
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float puffDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                alpha *= saturate((sceneDepth - puffDepth) / max(_Softness, 0.01));
                // A puff right in front of the eye would fill the screen.
                alpha *= saturate((puffDepth - 0.3) / max(_NearFade, 0.01));
                clip(alpha - 0.002);

                float3 viewDir = normalize(input.positionWS - _WorldSpaceCameraPos);
                half3 light = LabyrinthParticleLight(input.positionWS, viewDir, screenUV, 0.3, 1.0);
                light *= lerp(1.0 - _DustColor.a, 1.0, puff.r);
                half3 color = _DustColor.rgb * input.color.rgb * light;
                color = LabyrinthApplyFog(color, input.positionWS);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
