// The full-screen fog pass: reads the depth buffer, finds the world position of every
// opaque pixel and blends the fog of Include/LabyrinthFog.hlsl over it. Sky pixels are left
// alone, because the sky dissolves its own horizon with the same functions.
// Drawn by LabyrinthFogFeature right after the skybox, straight onto the camera colour
// with alpha blending, so there is no copy of the frame.
//
// Cost: one depth read and one noise read per pixel.
Shader "Hidden/Labyrinth/Fog"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "LabyrinthFog"

            ZTest Always
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment FogFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Include/LabyrinthFog.hlsl"

            half4 FogFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                float rawDepth = SampleSceneDepth(uv);

            #if UNITY_REVERSED_Z
                bool isSky = rawDepth <= 0.0;
                float deviceDepth = rawDepth;
            #else
                bool isSky = rawDepth >= 1.0;
                float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
            #endif

                float3 positionWS = ComputeWorldSpacePosition(uv, deviceDepth, UNITY_MATRIX_I_VP);
                float3 viewDirWS = normalize(positionWS - _WorldSpaceCameraPos);

                half amount = isSky ? 0.0 : LabyrinthFogAmount(positionWS);
                return half4(LabyrinthFogColorAt(viewDirWS, positionWS), amount);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
