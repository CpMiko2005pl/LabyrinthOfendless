// Scanned props of the labyrinth (boulders, crates, stumps, trunks) and the generated dead
// trees: the model's own albedo, normal and Poly Haven "arm" mask, graded to the cold,
// desaturated palette of the walls, darkened and glossed by the world wetness
// (_LabyrinthWetness) and mossed on what faces up. Opaque, so the labyrinth's full-screen
// fog pass fogs it like the walls.
//
// Per renderer the prop system sets Renderer.SetShaderUserValue: sky openness, a brightness
// variation and a moss bias (see Include/LabyrinthPropForwardPass.hlsl). Materials are made by
// Tools/Labyrinth/Build Prop Set, which resets every property not set there to the default
// written below: tune the look here or in PropSetBuilder, not in the Inspector.
Shader "Labyrinth/Prop"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Albedo", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _NormalMap("Normal", 2D) = "bump" {}
        [NoScaleOffset] _MaskMap("Mask (AO, roughness, metal)", 2D) = "white" {}

        [Header(Colour)]
        _Tint("Average colour", Color) = (0.45, 0.46, 0.46, 1)
        _Saturation("Saturation kept", Range(0, 1)) = 0.35
        _Variation("Brightness variation between copies", Range(0, 0.5)) = 0.12
        [HideInInspector] _Calibration("Calibration (average luminance x)", Vector) = (0.25, 0, 0, 0)

        [Header(Surface)]
        _NormalStrength("Normal strength", Range(0, 2)) = 1.0
        _Smoothness("Smoothness scale", Range(0, 1)) = 0.8
        _Metallic("Metal scale", Range(0, 1)) = 0.0
        _OcclusionStrength("Texture occlusion strength", Range(0, 1)) = 1.0
        _SkyOcclusionFloor("Ambient light left where no sky is visible", Range(0, 1)) = 0.36

        [Header(Moss)]
        _MossColor("Colour", Color) = (0.24, 0.31, 0.15, 1)
        _MossAmount("Amount", Range(0, 2)) = 0.8

        [Header(Water)]
        _Porosity("How readily it gets wet", Range(0, 1)) = 1.0
        _WetDarkening("Albedo when soaked", Range(0.2, 1)) = 0.55
        _WetSmoothness("Smoothness when soaked", Range(0, 1)) = 0.65

        [Header(Worn iron)]
        _Wear("Rust variation and bare metal on rounded edges", Range(0, 1)) = 0

        [Header(Fallen masonry)]
        [Toggle(_RUBBLE)] _Rubble("Merged rubble: world-projected textures, data in vertex colours", Float) = 0
        _TriplanarTile("Metres per texture tile", Float) = 3.0
        [NoScaleOffset] _MossMap("Moss albedo", 2D) = "grey" {}
        [HideInInspector] _MossAverage("Average linear colour of the moss albedo", Vector) = (0.034, 0.082, 0.009, 0)

        [Header(Burning)]
        [HDR] _GlowColor("Glow while burning", Color) = (0, 0, 0, 1)
        _GlowPattern("Glow pattern (0 even, 1 embers)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5

            #pragma vertex LabyrinthPropVertex
            #pragma fragment LabyrinthPropFragment

            #pragma shader_feature_local _RUBBLE

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            // No URP fog keywords: the labyrinth's own fog pass fogs this surface.

            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthPropInput.hlsl"
            #include "Include/LabyrinthPropForwardPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags
            {
                "LightMode" = "ShadowCaster"
            }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5

            #pragma vertex LabyrinthShadowVertex
            #pragma fragment LabyrinthShadowFragment

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #define LABYRINTH_SHADOW_CASTER_PASS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthPropInput.hlsl"
            #include "Include/LabyrinthDepthPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags
            {
                "LightMode" = "DepthOnly"
            }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5

            #pragma vertex LabyrinthDepthOnlyVertex
            #pragma fragment LabyrinthDepthOnlyFragment

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthPropInput.hlsl"
            #include "Include/LabyrinthDepthPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags
            {
                "LightMode" = "DepthNormals"
            }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5

            #pragma vertex LabyrinthDepthNormalsVertex
            #pragma fragment LabyrinthDepthNormalsFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #define LABYRINTH_DEPTH_NORMALS_PASS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthPropInput.hlsl"
            #include "Include/LabyrinthDepthPasses.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
