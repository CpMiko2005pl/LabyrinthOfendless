// Walls of the labyrinth: huge stone blocks at true scale with a second stone mixed in per
// wall section, moss in the shade, at the base and on the tops, a damp base, weathering
// streaks under the wall tops and lichen. Textures are projected in world space from the
// face normal, so the mesh needs no UVs and neighbouring fragments never show a seam.
//
// Vertex colour (see FragmentMeshBuilder): r = sky openness, b = low-frequency moss noise,
// a = metres below the wall top / 16 (0 on the tops). g (a tint per wall section) is not read.
// Global: _LabyrinthWetness (0 dry .. 1 soaked), set by WorldWetness.
//
// The pass list and keywords follow URP 17.3 Lit.shader. Textures, tile sizes and the
// calibration vectors are assigned by Tools/Labyrinth/Build World Materials, which resets
// every other property of the material to the default written below: tune the look here.
Shader "Labyrinth/Stone Wall"
{
    Properties
    {
        [Header(Main stone)]
        [NoScaleOffset] _StoneAAlbedo("Albedo", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _StoneANormal("Normal", 2D) = "bump" {}
        [NoScaleOffset] _StoneAMask("Mask (AO, roughness, height)", 2D) = "white" {}
        _StoneATile("Metres per tile", Float) = 3.0
        _StoneAColor("Average colour", Color) = (0.47, 0.49, 0.51, 1)
        _StoneASaturation("Saturation kept", Range(0, 1)) = 0.3
        _StoneANormalStrength("Normal strength", Range(0, 3)) = 1.0
        [HideInInspector] _StoneACalibration("Calibration (normal tilt xy, average luminance z)", Vector) = (0, 0, 0.25, 0)

        [Header(Second stone)]
        [NoScaleOffset] _StoneBAlbedo("Albedo", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _StoneBNormal("Normal", 2D) = "bump" {}
        [NoScaleOffset] _StoneBMask("Mask (AO, roughness, height)", 2D) = "white" {}
        _StoneBTile("Metres per tile", Float) = 3.0
        _StoneBColor("Average colour", Color) = (0.43, 0.44, 0.44, 1)
        _StoneBSaturation("Saturation kept", Range(0, 1)) = 0.3
        _StoneBNormalStrength("Normal strength", Range(0, 3)) = 1.0
        [HideInInspector] _StoneBCalibration("Calibration (normal tilt xy, average luminance z)", Vector) = (0, 0, 0.25, 0)
        _SecondStoneAmount("Share of the walls", Range(0, 1)) = 0.3

        [Header(Moss)]
        [NoScaleOffset] _MossAlbedo("Albedo", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _MossNormal("Normal", 2D) = "bump" {}
        [NoScaleOffset] _MossMask("Mask (AO, roughness, height)", 2D) = "white" {}
        _MossTile("Metres per tile", Float) = 1.5
        _MossColor("Average colour", Color) = (0.31, 0.42, 0.20, 1)
        _MossSaturation("Saturation kept", Range(0, 1)) = 0.7
        _MossNormalStrength("Normal strength", Range(0, 4)) = 1.2
        [HideInInspector] _MossCalibration("Calibration (normal tilt xy, average luminance z)", Vector) = (0, 0, 0.07, 0)
        [HideInInspector] _MossAverage("Average linear colour of the albedo", Vector) = (0.034, 0.082, 0.009, 0)
        _MossAmount("Amount", Range(0, 2)) = 1.0
        _MossBaseHeight("Height it climbs from the ground (m)", Range(0.1, 6)) = 2.2
        _MossTopReach("Depth it hangs below the top (m)", Range(0.05, 3)) = 1.2
        _MossShadeBoost("Extra in closed corridors", Range(0, 2)) = 0.6
        _MossSoftness("Edge softness", Range(0.02, 1)) = 0.2
        _StainColor("Film before the moss (multiplied)", Color) = (0.72, 0.95, 0.58, 1)

        [Header(Lichen)]
        _LichenColor("Colour", Color) = (0.68, 0.71, 0.67, 1)
        _LichenAmount("Amount", Range(0, 1)) = 0.55

        [Header(Water)]
        _WetBaseHeight("Height of the damp base (m)", Range(0.1, 6)) = 1.3
        _WetDarkening("Albedo of soaked stone", Range(0.2, 1)) = 0.55
        _WetSmoothness("Smoothness of soaked stone", Range(0, 1)) = 0.7

        [Header(Tide line (lands with standing water))]
        _TideHeight("Height of the algae band (m, 0 = none)", Range(0, 2)) = 0
        _TideColor("Colour of the band (multiplied)", Color) = (0.42, 0.46, 0.30, 1)

        [Header(Glowing veins (Glebia only))]
        [NoScaleOffset] _VeinEmissive("Vein emissive map", 2D) = "black" {}
        _VeinTile("Metres per tile", Float) = 3.0
        [HDR] _VeinColor("Glow colour (multiplied)", Color) = (0, 0, 0, 1)
        _VeinIntensity("Intensity (0 = none)", Range(0, 4)) = 0

        [Header(Fire soot and heat bleach (Popielisko only))]
        _SootAmount("Amount (0 = none)", Range(0, 2)) = 0
        _SootColor("Soot colour", Color) = (0.030, 0.027, 0.025, 1)
        _SootBleachColor("Heat-bleached stone colour", Color) = (0.55, 0.52, 0.48, 1)

        [Header(Streaks)]
        _StreakColor("Colour (multiplied)", Color) = (0.62, 0.63, 0.58, 1)
        _StreakAmount("Amount", Range(0, 1)) = 0.5
        _StreakLength("Longest streak (m)", Range(0.5, 12)) = 6.0

        [Header(Variation and light)]
        _MacroVariation("Large-scale brightness variation", Range(0, 0.5)) = 0.18
        _FarVariation("Tiling break-up", Range(0, 1)) = 0.5
        _SkyOcclusionFloor("Ambient light left where no sky is visible", Range(0, 1)) = 0.36
        _OcclusionStrength("Texture occlusion strength", Range(0, 1)) = 1.0
        [NoScaleOffset] _NoiseMap("Noise (four frequencies)", 2D) = "grey" {}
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

            #pragma vertex LabyrinthForwardVertex
            #pragma fragment LabyrinthForwardFragment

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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthCommon.hlsl"
            #include "Include/LabyrinthWallInput.hlsl"
            #include "Include/LabyrinthWallSurface.hlsl"
            #include "Include/LabyrinthForwardPass.hlsl"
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

            // Tells directional from punctual light shadows, which apply the normal bias differently.
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #define LABYRINTH_SHADOW_CASTER_PASS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthWallInput.hlsl"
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
            #include "Include/LabyrinthWallInput.hlsl"
            #include "Include/LabyrinthDepthPasses.hlsl"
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
            #include "Include/LabyrinthWallInput.hlsl"
            #include "Include/LabyrinthDepthPasses.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
