// Dry leaves of the Dead Forest falling and blowing in a box that travels with the camera.
//
// The mesh (LeafFallRenderer, Scripts/Environment) holds a few hundred quads, all four corners
// of one quad at the same point: POSITION is the leaf's place in a unit box, TEXCOORD0.xy the
// corner, TEXCOORD0.z which leaf of the 4 x 4 atlas, TEXCOORD0.w its phase, TEXCOORD1.x its
// rank (leaves above _LeafAmount are not drawn) and TEXCOORD1.y a random size. The vertex
// shader moves every leaf by the distance the air has carried it, wraps it into the box
// around _LeafCenter, lets it flutter from side to side and tumble about two axes. The atlas
// (T_FallingLeaves_4x4) is ambientCG's Leaf Set 030, colour with opacity in alpha. A leaf is
// lit on both faces by the sky, the sun or moon (with its shadow and the light through the
// leaf) and the lights in reach, and fogged with LabyrinthApplyFog. Under stone none falls:
// _RainOcclusion is the rain's map of where a falling drop stops.
Shader "Labyrinth/FallingLeaves"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Leaf atlas (4 x 4, alpha = opacity)", 2D) = "white" {}
        _Brightness("Brightness", Range(0, 4)) = 1
        _Cutoff("Alpha cut-off", Range(0, 1)) = 0.45
        _LeafSize("Leaf size range, m (x min, y max)", Vector) = (0.16, 0.28, 0, 0)
        _AtlasCells("Atlas cells per side (4 leaves, 2 ash flakes)", Float) = 4
        _LeafBox("Box: x across, y high, z above the camera", Vector) = (20, 11, 2.5, 0)
        _LeafCenter("Centre of the box, world", Vector) = (0, 0, 0, 0)
        _LeafOffset("Carried at speed 1, m (wrapped)", Vector) = (0, 0, 0, 0)
        _LeafAmount("Share of the leaves that fly", Range(0, 1)) = 1
        [NoScaleOffset] _RainOcclusion("Height where falling stops, ring map (RFloat)", 2D) = "black" {}
        _RainOcclusionParams("Occlusion: x 1 / cell size, y cells per side", Vector) = (1, 32, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+9"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "Leaves"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex LeafVertex
            #pragma fragment LeafFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Include/LabyrinthFog.hlsl"
            #include "Include/LabyrinthWeather.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_RainOcclusion);

            CBUFFER_START(UnityPerMaterial)
                float4 _LeafBox;
                float4 _LeafCenter;
                float4 _LeafOffset;
                float4 _LeafSize;
                float4 _RainOcclusionParams;
                half _Brightness;
                half _Cutoff;
                half _LeafAmount;
                float _AtlasCells;
            CBUFFER_END

            struct Attributes
            {
                float3 seed   : POSITION;
                float4 corner : TEXCOORD0;
                float2 rank   : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS    : TEXCOORD2;
                half alpha        : TEXCOORD3;
            };

            Varyings LeafVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                if (input.rank.x >= _LeafAmount)
                {
                    output.positionCS = float4(0.0, 0.0, -1.0, 1.0);
                    return output;
                }

                float3 box = float3(_LeafBox.x, _LeafBox.y, _LeafBox.x);
                float phase = input.corner.w;
                // Three speed classes, as the rain: _LeafOffset wraps at four boxes.
                float speed = 0.75 + 0.25 * floor(frac(phase * 7.31) * 2.999);
                float3 inPattern = input.seed * box + _LeafOffset.xyz * speed;
                float3 centre = _LeafCenter.xyz + _LabyrinthOrigin.xyz;
                float3 relative = (frac((inPattern - centre) / box + 0.5) - 0.5) * box;

                // Flutter: a leaf swings from side to side as it sinks.
                float t = _Time.y;
                float p = phase * 6.2831853;
                relative += float3(sin(t * 1.7 + p) * 0.4, sin(t * 2.3 + p * 1.7) * 0.1, cos(t * 1.3 + p * 1.3) * 0.4);
                float3 leafWS = _LeafCenter.xyz + relative;

                float3 edge = saturate((0.5 - abs(relative) / box) * float3(6.0, 5.0, 6.0));
                half alpha = edge.x * edge.y * edge.z;

                // Tumble: yaw a, pitch b and a rocking roll c.
                float a = t * (0.5 + phase) + p * 3.0;
                float b = t * (1.1 + frac(phase * 13.7) * 1.6) + p * 5.0;
                float c = sin(t * 1.1 + p * 2.0) * 0.9;
                float sa = sin(a), ca = cos(a), sb = sin(b), cb = cos(b), sc = sin(c), cc = cos(c);
                float3 right = float3(cc * ca, sc, -cc * sa);
                float3 forward = float3(sb * sc * ca + cb * sa, -sb * cc, -sb * sc * sa + cb * ca);

                float toLeaf = distance(leafWS, _WorldSpaceCameraPos);
                // Not in the eye: leaves fade out over the first metre and a half.
                alpha *= saturate((toLeaf - 0.4) * 0.9);

                float2 under = floor(leafWS.xz * _RainOcclusionParams.x);
                float stop = SAMPLE_TEXTURE2D_LOD(_RainOcclusion, sampler_PointRepeat, (under + 0.5) / _RainOcclusionParams.y, 0).r;
                if (leafWS.y < stop || alpha <= 0.002)
                {
                    output.positionCS = float4(0.0, 0.0, -1.0, 1.0);
                    return output;
                }

                float size = lerp(_LeafSize.x, _LeafSize.y, input.rank.y);
                float3 positionWS = leafWS + right * ((input.corner.x - 0.5) * size) + forward * ((input.corner.y - 0.5) * size);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = (half3)normalize(cross(forward, right));
                float cells = max(_AtlasCells, 1.0);
                float tile = floor(input.corner.z * (cells * cells - 0.001));
                float2 cell = float2(fmod(tile, cells), floor(tile / cells));
                output.uv = (cell + input.corner.xy) / cells;
                output.alpha = alpha;
                return output;
            }

            half4 LeafFragment(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 leaf = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                clip(leaf.a - _Cutoff);

                float3 viewDir = normalize(input.positionWS - _WorldSpaceCameraPos);
                half3 normal = normalize(input.normalWS) * (front ? 1.0h : -1.0h);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

                // The sky on the face that looks up, the lights in reach (LabyrinthParticleLight
                // also brings the sun's light through a thin leaf), and the sun on its face.
                half3 light = SampleSH(normal) * 0.8 + LabyrinthParticleLight(input.positionWS, viewDir, screenUV, 0.6, 0.35);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                light += mainLight.color * (mainLight.shadowAttenuation * abs(dot(normal, mainLight.direction)) * 0.75);

                half3 color = leaf.rgb * light * _Brightness;
                color = LabyrinthApplyFog(color, input.positionWS);
                return half4(color, saturate((leaf.a - _Cutoff) * 6.0) * input.alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
