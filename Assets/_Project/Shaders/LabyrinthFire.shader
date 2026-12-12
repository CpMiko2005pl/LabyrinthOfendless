// Fire of the labyrinth: the flames over a fire pit and the embers that rise from it.
// Additive, so it only adds light; it fades with the fog in front of it instead of taking
// the fog's colour (Include/LabyrinthFog.hlsl, "additive effects").
//
// _Mode 0, flames: every quad of the mesh is a billboard that turns about the vertical axis
// to face the camera. Its four vertices sit at the centre of the flame; TEXCOORD1.xy holds
// the corner's offset in metres (x to the right, y up) and TEXCOORD1.z a seed. The shape is
// a tongue that narrows upward, eaten away by the world noise (_LabyrinthNoise) scrolling up.
// _Mode 1, embers: particles from a ParticleSystem; a soft round dot in the vertex colour.
Shader "Labyrinth/Fire"
{
    Properties
    {
        _Mode("Mode (0 flames, 1 embers)", Float) = 0
        [HDR] _OuterColor("Outer colour", Color) = (1.7, 0.36, 0.06, 1)
        [HDR] _InnerColor("Inner colour", Color) = (3.0, 1.25, 0.32, 1)
        _Intensity("Intensity", Range(0, 4)) = 1.0
        _Speed("Rise speed", Range(0, 4)) = 1.4
        _Erosion("How much the noise eats the shape", Range(0, 1)) = 0.6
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
            Name "Fire"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex FireVertex
            #pragma fragment FireFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthFog.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OuterColor;
                half4 _InnerColor;
                half _Mode;
                half _Intensity;
                half _Speed;
                half _Erosion;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
                float4 corner     : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4 color       : TEXCOORD2;
                float seed        : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings FireVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_Mode < 0.5)
                {
                    // Turn about the vertical axis to face the camera.
                    float3 toCamera = GetCameraPositionWS() - positionWS;
                    float2 flat = toCamera.xz;
                    float len = max(length(flat), 0.001);
                    float3 right = float3(flat.y / len, 0.0, -flat.x / len);
                    positionWS += right * input.corner.x + float3(0.0, input.corner.y, 0.0);
                }

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.color = input.color;
                output.seed = input.corner.z;
                return output;
            }

            half4 FireFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 color;

                if (_Mode < 0.5)
                {
                    float2 uv = input.uv;
                    float time = _Time.y * _Speed;
                    float2 seed = float2(input.seed * 0.37, input.seed * 0.71);

                    // Two layers of rising noise, the fine one faster; they bend the tongue
                    // sideways and eat its edges.
                    half coarse = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, float2(uv.x * 0.22, uv.y * 0.30 - time * 0.30) + seed).g;
                    half fine = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, float2(uv.x * 0.12, uv.y * 0.22 - time * 0.55) + seed * 1.7).b;
                    half lick = SAMPLE_TEXTURE2D(_LabyrinthNoise, sampler_LinearRepeat, float2(seed.x, uv.y * 0.15 - time * 0.2)).a;

                    half height = uv.y;
                    half sway = (lick - 0.5) * 0.35 * height;
                    half across = abs(uv.x - 0.5 - sway) * 2.0;
                    // Wide and round at the bottom, a point at the top.
                    half width = saturate(1.0 - height) * (0.75 + 0.25 * saturate(1.0 - height * 3.0));
                    width = sqrt(max(width, 0.0));
                    half body = saturate(1.0 - across / max(width, 0.02));
                    body *= saturate(height * 8.0);

                    half eaten = body - (coarse * 0.6 + fine * 0.4) * _Erosion * (0.4 + height);
                    half flame = saturate(eaten * 2.2);
                    half heat = saturate(flame * flame * (1.3 - height));
                    color = lerp(_OuterColor.rgb, _InnerColor.rgb, heat) * flame;
                }
                else
                {
                    half distanceFromCentre = length(input.uv - 0.5) * 2.0;
                    half dotShape = saturate(1.0 - distanceFromCentre);
                    dotShape *= dotShape;
                    color = _InnerColor.rgb * input.color.rgb * input.color.a * dotShape;
                }

                color *= _Intensity * (1.0 - LabyrinthFogAmount(input.positionWS));
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
