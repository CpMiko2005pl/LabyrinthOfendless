// Smoke of the labyrinth: a column of puffs rising from a fire and bending with the wind.
//
// The mesh (SmokeSystem, Scripts/Environment) holds one column: N quads whose four corners
// all sit at the base of the column (the object origin). TEXCOORD0.xy is the corner,
// TEXCOORD0.z the puff's place in the cycle (i / N), TEXCOORD0.w and TEXCOORD1.xy random
// numbers. Every puff climbs the column once per _SmokeMotion.x seconds, widening and
// thinning out, and starts again at the bottom with a new face, so the column never stops
// and never repeats. The vertex shader turns each puff to the camera; the fragment shader
// reads the puff from a flipbook (_Flipbook: columns, rows, 1 if the frames are a sequence
// the puff ages through), lights it like a thin cloud (Include/LabyrinthWeather.hlsl), adds
// the glow of the fire below, softens it where it meets the ground and walls, and fogs it
// with LabyrinthApplyFog. The part of the column above the fog layer is fogged like the sky
// behind it, so a column shows over the walls from further away than the walls themselves.
// To keep a far column readable it is densest at its foot, grows wider and a little denser
// with distance, and is pushed away from the colour of what lies behind it: darker than a
// bright sky, lighter than a dark one. Its top spreads and melts into the colour of the sky,
// as smoke does where it reaches the cloud deck. Premultiplied alpha.
Shader "Labyrinth/Smoke"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Flipbook", 2D) = "white" {}
        _Flipbook("Flipbook: columns, rows, sequence (1) or variants (0)", Vector) = (8, 8, 1, 0)
        _Smoke("Height, base width, top width (m), opacity", Vector) = (26, 1.2, 9, 0.55)
        _SmokeMotion("Rise seconds, wind bend (m per m), seed, swirl", Vector) = (26, 0.35, 0, 1)
        _SmokeWind("Wind: xyz direction x strength", Vector) = (0.9, 0, 0.4, 0)
        _SmokeColor("Albedo (rgb), self shadow (a)", Color) = (0.55, 0.55, 0.56, 0.5)
        [HDR] _SmokeGlow("Fire glow (rgb), height it reaches (a, m)", Color) = (1.6, 0.55, 0.15, 2.5)
        _Softness("Fade into the ground and walls, m", Float) = 1.2
        _NearFade("Fade near the camera, m", Float) = 2.0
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
            Name "Smoke"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex SmokeVertex
            #pragma fragment SmokeFragment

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
                float4 _Flipbook;
                float4 _Smoke;
                float4 _SmokeMotion;
                float4 _SmokeWind;
                half4 _SmokeColor;
                half4 _SmokeGlow;
                half _Softness;
                half _NearFade;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 corner     : TEXCOORD0;
                float2 random     : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv         : TEXCOORD0;   // xy: this frame, zw: the next one
                float3 positionWS : TEXCOORD1;
                half4 params      : TEXCOORD2;   // x: opacity, y: frame blend, z: height above the base, w: age
                half far          : TEXCOORD3;   // 0 near, 1 from about 600 m
            };

            float SmokeHash(float n)
            {
                return frac(sin(n * 12.9898 + 4.1414) * 43758.5453);
            }

            Varyings SmokeVertex(Attributes input)
            {
                Varyings output = (Varyings)0;

                float3 baseWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float seed = input.corner.w + _SmokeMotion.z;
                float t = _Time.y / max(_SmokeMotion.x, 0.1) + input.corner.z + _SmokeMotion.z * 0.37;
                float age = frac(t);
                float cycle = floor(t);
                // A new face every time the puff starts again at the bottom.
                float fresh = SmokeHash(seed * 91.7 + cycle * 7.31);
                float fresh2 = SmokeHash(seed * 17.3 + cycle * 3.17 + 0.5);

                // Buoyant smoke shoots up and slows down as it cools.
                float height = _Smoke.x * pow(age, 0.75);
                float width = lerp(_Smoke.y, _Smoke.z, pow(age, 0.6)) * lerp(0.75, 1.25, fresh);

                // Further than a hundred metres or so the column swells, so it stays more than a
                // hairline above the walls.
                float far = saturate((length(_WorldSpaceCameraPos - baseWS) - 120.0) / 480.0);
                width *= 1.0 + far * 0.9;

                // The wind bends the column more the higher it climbs; eddies push the puffs
                // aside, slowly at the bottom and more on top.
                float3 wind = _SmokeWind.xyz;
                float3 side = normalize(float3(-wind.z, 0.0, wind.x) + float3(1e-4, 0.0, 0.0));
                float3 drift = wind * (_SmokeMotion.y * height * (0.35 + 0.65 * age));
                float swirl = sin(age * 5.0 + seed * 31.0 + cycle) * 0.5 + sin(age * 11.0 + seed * 7.0) * 0.25;
                drift += side * (swirl * width * 0.35 * _SmokeMotion.w);
                drift += float3(fresh - 0.5, 0.0, fresh2 - 0.5) * width * 0.3;
                float3 centreWS = baseWS + float3(0.0, height, 0.0) + drift;

                // Turned to the camera and spun a little about the view axis.
                float3 toCamera = _WorldSpaceCameraPos - centreWS;
                float distanceToCamera = length(toCamera);
                float3 forward = toCamera / max(distanceToCamera, 0.001);
                float3 right = normalize(cross(float3(0.0, 1.0, 0.0), forward) + float3(1e-4, 0.0, 0.0));
                float3 up = cross(forward, right);
                float angle = fresh2 * 6.2832 + age * (fresh - 0.5) * 2.0;
                float s = sin(angle);
                float c = cos(angle);
                float2 offset = (input.corner.xy - 0.5) * width;
                offset = float2(offset.x * c - offset.y * s, offset.x * s + offset.y * c);
                float3 positionWS = centreWS + right * offset.x + up * offset.y;

                // Thick at the foot, thinning as it climbs.
                half opacity = smoothstep(0.0, 0.06, age) * pow(1.0 - age, 1.5) * lerp(1.55, 1.0, sqrt(age))
                    * _Smoke.w * lerp(0.7, 1.0, input.random.x) * (1.0 + far * 0.5);
                // A puff right in front of the eye would fill the screen.
                opacity *= saturate((distanceToCamera - width * 0.5 - 0.3) / max(_NearFade, 0.01));

                // Flipbook: a sequence ages with the puff; a set of variants gives each puff its own.
                float frames = _Flipbook.x * _Flipbook.y;
                float frame = _Flipbook.z > 0.5 ? age * (frames - 1.0) : floor(fresh * frames);
                float first = floor(frame);
                float second = _Flipbook.z > 0.5 ? min(first + 1.0, frames - 1.0) : first;
                float2 cellSize = 1.0 / _Flipbook.xy;
                float2 cornerUV = input.corner.xy;
                float2 cellA = float2(fmod(first, _Flipbook.x), _Flipbook.y - 1.0 - floor(first / _Flipbook.x));
                float2 cellB = float2(fmod(second, _Flipbook.x), _Flipbook.y - 1.0 - floor(second / _Flipbook.x));

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = float4((cellA + cornerUV) * cellSize, (cellB + cornerUV) * cellSize);
                output.params = half4(opacity, frame - first, height, age);
                output.far = far;
                return output;
            }

            half4 SmokeFragment(Varyings input) : SV_Target
            {
                half opacity = input.params.x;
                clip(opacity - 0.002);

                half4 a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.xy);
                half4 b = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.zw);
                half4 puff = lerp(a, b, input.params.y);
                half alpha = puff.a * opacity;

                // Soft where the puff passes through the ground or a wall.
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float puffDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                alpha *= saturate((sceneDepth - puffDepth) / max(_Softness, 0.01));
                clip(alpha - 0.002);

                float3 viewDir = normalize(input.positionWS - _WorldSpaceCameraPos);
                half3 light = LabyrinthParticleLight(input.positionWS, viewDir, screenUV, 0.35, 1.0);
                // The thick heart of a puff is darker than its thin edge.
                light *= lerp(1.0 - _SmokeColor.a, 1.0, puff.r);
                half3 color = _SmokeColor.rgb * light;

                // The fire lights the smoke above it from below, flickering.
                half flicker = 0.85 + 0.15 * sin(_Time.y * 13.0 + input.params.w * 9.0) * sin(_Time.y * 7.3);
                color += _SmokeGlow.rgb * (exp(-input.params.z / max(_SmokeGlow.a, 0.01)) * flicker * (0.6 + 0.4 * puff.r));

                color = LabyrinthApplyFog(color, LabyrinthFogLayerPoint(input.positionWS));

                // Contrast with what lies behind: the fog or sky along the same ray.
                half3 behind = LabyrinthFogColor(viewDir);
                half brightness = Luminance(behind);
                half bright = smoothstep(0.04, 0.3, brightness);
                half3 contrast = behind * lerp(1.7, 0.5, bright) + _SmokeColor.rgb * (0.025 * (1.0 - bright));
                color = lerp(color, contrast, lerp(0.2, 0.6, input.far));

                // The top melts into the sky.
                color = lerp(color, behind, smoothstep(0.6, 1.0, input.params.w) * 0.5);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
