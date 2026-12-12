// Vegetation of the labyrinth: ivy leaves, grass blades and fern fronds drawn as flat cards
// cut out of an atlas. Opaque and alpha-tested, so the depth passes, SSAO, shadows and the
// full-screen fog treat it like any other solid surface. Two-sided, lit softly through the
// leaf, darker where the walls hide the sky, glossy when wet, moved by the wind and
// dissolved with distance card by card instead of popping.
//
// Mesh data (see Include/LabyrinthFoliageInput.hlsl) comes from VegetationMeshBuilder.
// Globals: _LabyrinthWetness (WorldWetness), _LabyrinthWind and _LabyrinthWindPhase
// (WorldWind, Include/LabyrinthWind.hlsl).
//
// The pass list and keywords follow URP 17.3 Lit.shader, as in Labyrinth/Stone Wall.
// Textures, the measured average colour and the values that differ between ivy, grass and
// ferns are assigned by Tools/Labyrinth/Build Foliage Materials (FoliageMaterialBuilder),
// which resets every other property to the default written below: tune the look there and
// here, not in the Inspector.
Shader "Labyrinth/Foliage"
{
    Properties
    {
        [Header(Leaf)]
        [NoScaleOffset] _BaseMap("Colour (rgb) and opacity (a)", 2D) = "white" {}
        [NoScaleOffset] [Normal] _NormalMap("Normal", 2D) = "bump" {}
        _Cutoff("Alpha cutoff", Range(0.05, 0.95)) = 0.4
        _Tint("Average colour", Color) = (0.30, 0.40, 0.22, 1)
        _Saturation("Saturation kept", Range(0, 1.5)) = 0.8
        [HideInInspector] _AverageColor("Average linear colour of the texture", Vector) = (0.2, 0.27, 0.13, 0)
        _Variation("Brightness variation between leaves", Range(0, 0.6)) = 0.25
        _DryColor("Colour of dry leaves", Color) = (0.55, 0.47, 0.25, 1)
        _DryAmount("Share of dry leaves", Range(0, 1)) = 0.08
        _NormalStrength("Normal strength", Range(0, 3)) = 1.0

        [Header(Light)]
        _NormalBend("Rounding of the lighting", Range(0, 1)) = 0.5
        _Translucency("Light through the leaf", Range(0, 2)) = 0.7
        _TranslucencyColor("Colour of that light", Color) = (0.75, 0.95, 0.35, 1)
        _BaseOcclusion("Ambient light left at the foot", Range(0, 1)) = 0.6
        _SkyOcclusionFloor("Ambient light left where no sky is visible", Range(0, 1)) = 0.36

        [Header(Water)]
        _Smoothness("Smoothness dry", Range(0, 1)) = 0.25
        _WetSmoothness("Smoothness soaked", Range(0, 1)) = 0.7
        _WetDarkening("Albedo of a soaked leaf", Range(0.2, 1)) = 0.8

        [Header(Wind)]
        _SwayAmplitude("Sway of the loosest parts (m)", Range(0, 1)) = 0.3
        _SwayFrequency("Sway speed", Range(0, 6)) = 1.4
        _FlutterAmplitude("Leaf flutter (m)", Range(0, 0.1)) = 0.012
        _FlutterFrequency("Flutter speed", Range(0, 30)) = 9.0
        _WindSurfaceLock("Never blown into its surface", Range(0, 1)) = 1.0

        [Header(Rendering)]
        [Enum(UnityEngine.Rendering.CompareFunction)] _ForwardZTest("Depth test of the lit pass", Float) = 3

        [Header(Distance)]
        _FadeStart("First cards disappear at (m)", Float) = 70.0
        _FadeEnd("Last cards disappear at (m)", Float) = 150.0
        _FadeSoftness("Width of the dissolve", Range(0.02, 0.5)) = 0.15
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        // Lays down the depth of the cut-out cards before they are lit. URP draws a pass with
        // this light mode in its opaque pass, ahead of the object's UniversalForward pass, so
        // the lit pass below can test for equal depth and shade every visible pixel exactly
        // once. Without it the dense, unsorted cards of a tuft are lit several times over, and
        // lighting them is what the vegetation costs.
        Pass
        {
            Name "DepthPrime"
            Tags
            {
                "LightMode" = "SRPDefaultUnlit"
            }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5

            #pragma vertex LabyrinthFoliageDepthVertex
            #pragma fragment LabyrinthFoliageDepthOnlyFragment

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthFoliageInput.hlsl"
            #include "Include/LabyrinthFoliagePasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ForwardLit"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            // Equal: only the pixels the DepthPrime pass left visible. (LEqual also works, at
            // the old cost.)
            ZWrite Off
            ZTest [_ForwardZTest]
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5

            #pragma vertex LabyrinthFoliageForwardVertex
            #pragma fragment LabyrinthFoliageForwardFragment

            // -------------------------------------
            // Universal Pipeline keywords (URP 17.3 Lit.shader, without lightmaps and probe volumes)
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

            // -------------------------------------
            // Unity defined keywords
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            // No URP fog keywords: the labyrinth's own fog pass fogs this surface.

            //--------------------------------------
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #define LABYRINTH_FOLIAGE_FORWARD_PASS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthCommon.hlsl"
            #include "Include/LabyrinthFoliageInput.hlsl"
            #include "Include/LabyrinthFoliagePasses.hlsl"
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
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5

            #pragma vertex LabyrinthFoliageShadowVertex
            #pragma fragment LabyrinthFoliageShadowFragment

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            // Tells directional from punctual light shadows, which apply the normal bias differently.
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #define LABYRINTH_FOLIAGE_SHADOW_PASS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthFoliageInput.hlsl"
            #include "Include/LabyrinthFoliagePasses.hlsl"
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
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5

            #pragma vertex LabyrinthFoliageDepthVertex
            #pragma fragment LabyrinthFoliageDepthOnlyFragment

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthFoliageInput.hlsl"
            #include "Include/LabyrinthFoliagePasses.hlsl"
            ENDHLSL
        }

        // Writes _CameraNormalsTexture, which SSAO reads.
        Pass
        {
            Name "DepthNormals"
            Tags
            {
                "LightMode" = "DepthNormals"
            }

            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5

            #pragma vertex LabyrinthFoliageDepthVertex
            #pragma fragment LabyrinthFoliageDepthNormalsFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #define LABYRINTH_FOLIAGE_DEPTH_NORMALS_PASS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthFoliageInput.hlsl"
            #include "Include/LabyrinthFoliagePasses.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
