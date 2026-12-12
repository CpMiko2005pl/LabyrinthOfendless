// The ravens of the labyrinth (Scripts/Wildlife), drawn instanced: hundreds of birds in a few
// draw calls, no skeleton and no GameObject per bird.
//
// The models come from Tools/blender/creatures/raven.py. Their vertex colour marks what moves:
// r the wings, g the head (and beak), b the tail. Per instance the flock code sets
//   _RavenPose   x: wing angle at rest (rad, + up), y: flap amplitude (rad), z: flap phase (rad),
//                w: head yaw (rad, perched) or head nod (rad, flying)
//   _RavenPose2  x: head pitch (rad, perched), y: tail angle (rad), z: brightness, w: hand fold
//                (0 open, 1 cupped for a landing) or, perched, a shrug of the folded wings
// The spread wing bends at two joints about the body's long axis: the arm from the shoulder
// (|x| = _Rig.x) to the wrist (|x| = _Rig.y), the hand beyond it, lagging the arm by a little.
//
// The birds are drawn in the transparent queue but opaque (ZWrite on, no blending), after the
// labyrinth's full-screen fog pass, and fog themselves through LabyrinthFogLayerPoint: a flock
// circling above the walls is fogged only for the way through the fog layer, so it can be
// seen from far away, like a smoke column. The plumage is near black with a blue-violet sheen
// where the texture's alpha (gloss) is high; thin parts are lit from whichever side faces the
// camera.
Shader "Labyrinth/Raven"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Albedo (A = gloss)", 2D) = "grey" {}
        _Tint("Tint", Color) = (1, 1, 1, 1)
        _Brightness("Brightness", Range(0, 4)) = 1
        _SheenColor("Sheen colour", Color) = (0.30, 0.38, 0.78, 1)
        _SheenStrength("Sheen strength", Range(0, 6)) = 1.6
        _SheenPower("Sheen sharpness", Range(2, 128)) = 26
        _RimStrength("Sky sheen at grazing angles", Range(0, 3)) = 0.9
        _Rig("Rig: x shoulder |x|, y wrist |x|, z shoulder height (m)", Vector) = (0.045, 0.28, 0.01, 0)
        _HeadPivot("Head pivot, model space", Vector) = (0, 0.29, 0.075, 0)
        _TailPivot("Tail pivot, model space", Vector) = (0, 0.112, -0.125, 0)
        [Toggle(_RAVEN_PERCHED)] _Perched("Perched model (head turns, wings folded)", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Transparent-60"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Raven"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            ZWrite On
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex RavenVertex
            #pragma fragment RavenFragment

            #pragma shader_feature_local _RAVEN_PERCHED
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Include/LabyrinthFog.hlsl"
            #include "Include/LabyrinthWeather.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _SheenColor;
                float4 _Rig;
                float4 _HeadPivot;
                float4 _TailPivot;
                half _Brightness;
                half _SheenStrength;
                half _SheenPower;
                half _RimStrength;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(RavenInstance)
                UNITY_DEFINE_INSTANCED_PROP(float4, _RavenPose)
                UNITY_DEFINE_INSTANCED_PROP(float4, _RavenPose2)
            UNITY_INSTANCING_BUFFER_END(RavenInstance)

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS    : TEXCOORD2;
                half brightness   : TEXCOORD3;
            };

            float2 Rotate2(float2 v, float angle)
            {
                float s = sin(angle);
                float c = cos(angle);
                return float2(v.x * c - v.y * s, v.x * s + v.y * c);
            }

            // Turns p (relative to a pivot) about the x axis (pitch, + lifts the front) and the y axis (yaw).
            float3 PitchYaw(float3 p, float pitch, float yaw)
            {
                p.zy = Rotate2(p.zy, pitch);
                p.xz = Rotate2(p.xz, -yaw);
                return p;
            }

            void Deform(inout float3 p, inout float3 n, float4 mask, float4 pose, float4 pose2)
            {
            #if defined(_RAVEN_PERCHED)
                // Head: looks about and up or down, turning about the neck.
                float3 head = _HeadPivot.xyz;
                p = head + PitchYaw(p - head, pose2.x * mask.g, pose.w * mask.g);
                n = PitchYaw(n, pose2.x * mask.g, pose.w * mask.g);

                // Tail: bobs about the rump.
                float3 tail = _TailPivot.xyz;
                float t = pose2.y * mask.b;
                p.zy = tail.zy + Rotate2(p.zy - tail.zy, t);
                n.zy = Rotate2(n.zy, t);

                // Folded wings: a shrug, the wings lifting off the back a little.
                p.y += mask.r * pose2.w * 0.012;
                p.x *= 1.0 + mask.r * pose2.w * 0.18;
            #else
                // Spread wings: arm about the shoulder, hand about the wrist, both about +z.
                float side = p.x >= 0.0 ? 1.0 : -1.0;
                float d = abs(p.x) - _Rig.x;
                float w = mask.r * step(0.0, d);
                float2 q = float2(d, p.y - _Rig.z);
                float armLength = _Rig.y - _Rig.x;
                float arm = pose.x + pose.y * sin(pose.z);
                float hand = arm + 0.55 * pose.y * sin(pose.z - 0.8) - pose2.w * 0.9;
                float2 wrist = Rotate2(float2(armLength, 0.0), arm);
                bool beyond = d > armLength;
                float2 r = beyond ? wrist + Rotate2(q - float2(armLength, 0.0), hand) : Rotate2(q, arm);
                float angle = (beyond ? hand : arm) * w;
                r = lerp(q, r, w);
                p.x = side * (_Rig.x + r.x);
                p.y = _Rig.z + r.y;
                float2 nq = Rotate2(float2(n.x * side, n.y), angle);
                n.x = nq.x * side;
                n.y = nq.y;

                // Head nods with the wing beat; the tail twists as the bird steers.
                float3 head = float3(0.0, 0.02, 0.12);
                p = head + PitchYaw(p - head, pose.w * mask.g, 0.0);
                float3 tail = float3(0.0, 0.0, -0.14);
                float roll = pose2.y * mask.b;
                p.xy = tail.xy + Rotate2(p.xy - tail.xy, roll * saturate((tail.z - p.z) * 6.0));
            #endif
            }

            Varyings RavenVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float4 pose = UNITY_ACCESS_INSTANCED_PROP(RavenInstance, _RavenPose);
                float4 pose2 = UNITY_ACCESS_INSTANCED_PROP(RavenInstance, _RavenPose2);

                float3 p = input.positionOS;
                float3 n = input.normalOS;
                Deform(p, n, input.color, pose, pose2);

                float3 positionWS = TransformObjectToWorld(p);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = (half3)TransformObjectToWorldNormal(n);
                output.uv = input.uv;
                output.brightness = (half)(pose2.z > 0.0 ? pose2.z : 1.0);
                return output;
            }

            half4 RavenFragment(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = tex.rgb * _Tint.rgb * (_Brightness * input.brightness);
                half gloss = tex.a;

                float3 toCamera = _WorldSpaceCameraPos - input.positionWS;
                float3 viewDir = normalize(toCamera);
                half3 normal = normalize(input.normalWS);
                normal = dot(normal, viewDir) < 0.0 ? -normal : normal;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half lit = mainLight.shadowAttenuation * saturate(dot(normal, mainLight.direction));
                half3 color = albedo * (mainLight.color * lit + SampleSH(normal));

                // The blue-violet gloss of the plumage: a highlight from the sun or moon and the
                // sky caught at grazing angles.
                half3 halfDir = normalize(mainLight.direction + viewDir);
                half highlight = pow(saturate(dot(normal, halfDir)), _SheenPower * (0.5 + gloss)) * gloss;
                color += _SheenColor.rgb * (_SheenStrength * highlight * lit) * mainLight.color;
                half grazing = 1.0 - saturate(dot(normal, viewDir));
                grazing *= grazing;
                color += _SheenColor.rgb * (_RimStrength * gloss * grazing * grazing) * SampleSH(reflect(-viewDir, normal));

            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half4 shadowMask = half4(1.0, 1.0, 1.0, 1.0);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light local = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                    half localLit = local.distanceAttenuation * local.shadowAttenuation * saturate(dot(normal, local.direction));
                    color += local.color * localLit * (albedo + _SheenColor.rgb * (gloss * 0.25));
                LIGHT_LOOP_END
            #endif

                color = LabyrinthApplyFog(color, LabyrinthFogLayerPoint(input.positionWS));
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
