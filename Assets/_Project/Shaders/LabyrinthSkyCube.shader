// Draws one face of the cubemap that wet stone and puddles reflect: the same sky as
// Labyrinth/Sky without the moon's disc and the stars, and with dark ground below the
// horizon. SkyReflection.cs draws a full-screen triangle with it into each face in turn.
Shader "Hidden/Labyrinth/Sky Cube Face"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "SkyCubeFace"

            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex FaceVertex
            #pragma fragment FaceFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthFog.hlsl"
            #include "Include/LabyrinthSky.hlsl"

            // The face: its centre, the direction of +s (right in the image) and of +t (down).
            float4 _FaceForward;
            float4 _FaceRight;
            float4 _FaceDown;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 faceCoord : TEXCOORD0;
            };

            Varyings FaceVertex(uint vertexID : SV_VertexID)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
                // The first row of a face is its top. Clip space y points up on every API,
                // and the first row of a render target is at the top where UVs start there.
                output.faceCoord = output.positionCS.xy;
            #if UNITY_UV_STARTS_AT_TOP
                output.faceCoord.y = -output.faceCoord.y;
            #endif
                return output;
            }

            half4 FaceFragment(Varyings input) : SV_Target
            {
                float3 direction = normalize(_FaceForward.xyz + input.faceCoord.x * _FaceRight.xyz + input.faceCoord.y * _FaceDown.xyz);
                half3 color = LabyrinthSkyColor(direction, false);
                // Reflections that point below the horizon see wet ground, not bright fog.
                color = lerp(color, _LabyrinthSkyGround.rgb, saturate(-direction.y * 5.0));
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
