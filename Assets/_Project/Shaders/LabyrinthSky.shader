// The skybox of the labyrinth: drifting overcast, sun and moon behind the clouds, stars in
// the gaps at night, a horizon that dissolves into the fog, and the Beacon. Everything it
// shows comes from the _Labyrinth... globals that AtmosphereSystem sets every frame, so the
// material has no properties. The sky itself is in Include/LabyrinthSky.hlsl.
//
// Cost: three reads of the 512 px noise texture per sky pixel, no loops.
Shader "Labyrinth/Sky"
{
    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Sky"

            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthFog.hlsl"
            #include "Include/LabyrinthSky.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 directionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings SkyVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // The skybox mesh is centred on the camera: its vertices are view directions.
                output.directionWS = mul((float3x3)UNITY_MATRIX_M, input.positionOS.xyz);
                return output;
            }

            half4 SkyFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 direction = normalize(input.directionWS);
                return half4(LabyrinthSkyColor(direction, true), 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
