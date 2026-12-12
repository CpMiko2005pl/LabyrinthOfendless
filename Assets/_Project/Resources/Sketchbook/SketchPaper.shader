Shader "Labyrinth/Sketchbook"
{
    Properties
    {
        _BaseMap("Paper and graphite", 2D) = "white" {}
        _Daylight("Daylight", Float) = 1
        _Lamp("Reflected flashlight", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Daylight;
                float _Lamp;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 page : TEXCOORD2;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(position);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = uv;
                o.page = position;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 paperUV = i.page.xy + float2(.5, 1.0 - 395.0 / 1254.0);
                half4 paper = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, paperUV);
                clip(paper.a - .45h);
                // Blend the atlas mark into the paper fibres, preserving soft pencil edges.
                half4 mark = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                if (i.page.z < 0) clip(mark.a - .045h);

                half3 sky = SampleSH(half3(0,1,0));
                half3 light = min(sky, 1.0h) * (.012h + .48h * _Daylight) + .18h * _Daylight;
                // At reading distance the spot is extremely bright. Compress the direct
                // contribution and account for light scattered across the open page.
                float2 delta = i.page.xy - float2(-.14, 0);
                light += _Lamp * (.19h + .21h * saturate(1.0 - dot(delta, delta) * 2.4));
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light local = GetAdditionalLight(lightIndex, i.positionWS);
                    half3 power = local.color * local.distanceAttenuation;
                    light += .16h * power / (1.0h + power);
                LIGHT_LOOP_END
                #endif
                // In deep shadow only the outline of the page remains distinguishable.
                half contrast = smoothstep(.003h, .085h, Luminance(light));
                if (i.page.z < 0)
                {
                    half graphite = saturate(mark.a * 1.25h) * contrast;
                    paper.rgb = lerp(paper.rgb, mark.rgb * .42h + paper.rgb * .075h, graphite);
                }
                return half4(paper.rgb * (light + .006h), 1);
            }
            ENDHLSL
        }
    }
}
