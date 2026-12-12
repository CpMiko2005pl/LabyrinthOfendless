// Rain of the labyrinth: falling streaks in a box that travels with the camera.
//
// The mesh (RainRenderer, Scripts/Environment) holds a few thousand quads, all four corners
// of one quad at the same point: POSITION is the drop's place in a unit box, TEXCOORD0.xy the
// corner, TEXCOORD0.z which streak of the atlas, TEXCOORD0.w its speed class, TEXCOORD1.x its
// rank (drops above _RainAmount are not drawn) and TEXCOORD1.y a random size. The vertex
// shader moves every drop by the distance the rain has fallen, wraps it into the box around
// _RainCenter, stretches the quad along the drop's velocity and turns it to the camera. Drops
// thinner than a pixel are widened and faded instead, so far rain does not flicker.
//
// The streak atlas (T_RainStreaks) is rendered in Blender from real water drops
// (Tools/blender/weather/rain_streaks.py): alpha is coverage, grey the glint pattern. The
// colour comes from the light around the drop: the sky, the sun or moon, fires, torches, the
// flashlight and lightning (Include/LabyrinthWeather.hlsl). The fog in front of each streak
// is applied with LabyrinthApplyFog. Under a roof, a gate vault or a lintel no rain falls:
// _RainOcclusion (RainOcclusion.cs) holds, for every square metre around the camera, the
// height of the first stone a falling drop would hit, and drops below it are not drawn.
Shader "Labyrinth/Rain"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Streak atlas", 2D) = "white" {}
        _Tiles("Streaks in the atlas", Float) = 8
        _TileAspect("Width / height of one streak tile", Float) = 0.125
        _Opacity("Opacity", Range(0, 1)) = 0.65
        _Brightness("Brightness", Range(0, 4)) = 1.1
        _StreakScale("Streak length / fall in one shutter", Range(0.5, 4)) = 2.0
        _RainBox("Box: x across, y high, z above the camera", Vector) = (22, 16, 3, 0)
        _RainCenter("Centre of the box, world", Vector) = (0, 0, 0, 0)
        _RainOffset("Fallen and drifted at speed 1, m (wrapped)", Vector) = (0, 0, 0, 0)
        _RainVelocity("Velocity at speed 1 (xyz, m/s), w: shutter s", Vector) = (0, -8, 0, 0.0167)
        _RainAmount("Share of the drops that fall", Range(0, 1)) = 1
        [NoScaleOffset] _RainOcclusion("Height where the rain stops, ring map (RFloat)", 2D) = "black" {}
        _RainOcclusionParams("Occlusion: x 1 / cell size, y cells per side", Vector) = (1, 32, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "Rain"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex RainVertex
            #pragma fragment RainFragment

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
                float4 _RainBox;
                float4 _RainCenter;
                float4 _RainOffset;
                float4 _RainVelocity;
                float4 _RainOcclusionParams;
                half _Tiles;
                half _TileAspect;
                half _Opacity;
                half _Brightness;
                half _StreakScale;
                half _RainAmount;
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
                half alpha        : TEXCOORD2;
            };

            Varyings RainVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                if (input.rank.x >= _RainAmount)
                {
                    // Not falling now: all four corners on one point, nothing is drawn.
                    output.positionCS = float4(0.0, 0.0, -1.0, 1.0);
                    return output;
                }

                float3 box = float3(_RainBox.x, _RainBox.y, _RainBox.x);
                // Three speed classes, 0.75, 1 and 1.25 times the base speed. _RainOffset wraps
                // at four box sizes, a whole number of boxes for every class, so the wrap never
                // shows as a jump.
                float speed = 0.75 + 0.25 * floor(input.corner.w * 2.999);
                float3 inPattern = input.seed * box + _RainOffset.xyz * speed;
                float3 centre = _RainCenter.xyz + _LabyrinthOrigin.xyz;
                float3 relative = (frac((inPattern - centre) / box + 0.5) - 0.5) * box;
                float3 dropWS = _RainCenter.xyz + relative;

                // Fade out toward the walls of the box, so drops never pop in or out where it wraps.
                float3 edge = saturate((0.5 - abs(relative) / box) * float3(7.0, 5.0, 7.0));
                half alpha = edge.x * edge.y * edge.z;

                float3 velocity = _RainVelocity.xyz * speed;
                float fall = length(velocity);
                float3 along = velocity / max(fall, 0.001);
                float streakLength = fall * _RainVelocity.w * _StreakScale * lerp(0.85, 1.15, input.rank.y) / 0.8;

                float3 toDrop = dropWS - _WorldSpaceCameraPos;
                float toDropLength = length(toDrop);
                float3 viewDir = toDrop / max(toDropLength, 0.001);
                float3 across = cross(along, viewDir);
                float acrossLength = length(across);
                across = acrossLength > 0.001 ? across / acrossLength : float3(1.0, 0.0, 0.0);

                // Too close to the eye a streak would cross the screen as a hard line: the eye does
                // not focus there, so near drops fade out over the first two and a half metres.
                // A drop seen end-on is gone; drops differ a little in how much light they catch.
                alpha *= saturate((toDropLength - 0.6) * 0.4) * saturate(acrossLength * 3.0);
                alpha *= lerp(0.55, 1.0, input.rank.y);

                // A streak's core is about a quarter of its tile. Below a pixel and a half it is
                // widened, and faded by as much, so its total light stays the same.
                float width = streakLength * _TileAspect;
                float core = width * 0.25;
                float pixel = LabyrinthPixelSize(toDropLength);
                float widen = max(1.0, pixel * 1.5 / max(core, 1e-5));
                width *= widen;
                alpha /= widen;

                // No rain under stone: below the height where a drop over this cell stops.
                float2 cell = floor(dropWS.xz * _RainOcclusionParams.x);
                float stop = SAMPLE_TEXTURE2D_LOD(_RainOcclusion, sampler_PointRepeat, (cell + 0.5) / _RainOcclusionParams.y, 0).r;
                if (dropWS.y < stop)
                {
                    alpha = 0.0;
                }

                if (alpha <= 0.002)
                {
                    output.positionCS = float4(0.0, 0.0, -1.0, 1.0);
                    return output;
                }

                float3 positionWS = dropWS + along * ((input.corner.y - 0.5) * streakLength) + across * ((input.corner.x - 0.5) * width);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                float tile = floor(input.corner.z * _Tiles * 0.999);
                output.uv = float2((tile + input.corner.x) / _Tiles, input.corner.y);
                output.alpha = alpha;
                return output;
            }

            half4 RainFragment(Varyings input) : SV_Target
            {
                half4 streak = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half alpha = streak.a * input.alpha * _Opacity;
                clip(alpha - 0.002);

                float3 viewDir = normalize(input.positionWS - _WorldSpaceCameraPos);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                // A drop shows what it refracts: mostly the bright sky above and around it,
                // and the lights it passes, strongly when one looks toward them through it.
                half3 light = LabyrinthParticleLight(input.positionWS, viewDir, screenUV, 1.0, 0.9);
                light += LabyrinthFogColor(viewDir) * 0.35;
                half3 color = light * (_Brightness * (0.55 + 0.9 * streak.r));

                color = LabyrinthApplyFog(color, input.positionWS);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
