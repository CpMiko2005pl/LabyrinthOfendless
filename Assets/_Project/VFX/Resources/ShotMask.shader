Shader "Hidden/ShotMask"
{
    Properties
    {
        _BaseMap ("Particle", 2D) = "black" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Blood ("Blood atlas", Float) = 0
        _DstBlend ("Destination", Float) = 10
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha [_DstBlend]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Blood;
            CBUFFER_END
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half fog : TEXCOORD1;
            };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                if (_Blood > 0)
                {
                    half4 stain = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv * .49 + .005);
                    return half4(MixFog(stain.rgb * _BaseColor.rgb, i.fog), stain.a * _BaseColor.a);
                }
                half mask = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).r;
                float2 edge = min(i.uv, 1 - i.uv);
                half fade = smoothstep(0, .12, min(edge.x, edge.y));
                return half4(MixFog(_BaseColor.rgb, i.fog), fade * saturate(_BaseColor.a * sqrt(mask)));
            }
            ENDHLSL
        }
    }
}
