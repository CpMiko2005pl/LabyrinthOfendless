// Ground of the labyrinth: large worn slabs in the corridors and cobbles in the open
// chambers, meeting at the doorways in a ragged, height-blended edge; packed dirt, mud in
// the hollows and leaf litter along the walls over both, blended by height, with moss in
// the joints and puddles that fill the low parts of the height map as the world gets
// wetter. Textures are projected in world space, so the mesh needs no UVs and neighbouring
// fragments never show a seam.
//
// In a forest land (_LeavesCover above 0) dry leaves carpet most of the floor: deep against
// the walls and in the corners, where the ground mesh itself rises into drifts, and thin in
// the middle, where the paving shows through in ragged patches.
//
// Vertex colour (see FragmentMeshBuilder): r = sky openness, g = chamber weight (0 in a
// corridor, 1 in a chamber), b = low-frequency noise, a = clearance from the walls (0 at a
// wall foot, 1 two metres away or more).
// uv1: x = soil weight (0 paving, 1 the paving has gone under soil: where the grass grows),
// y = wear (1 on the threshold stone of a gateway).
// Global: _LabyrinthWetness (0 dry .. 1 soaked), set by WorldWetness.
// In a land with standing water (_WaterLine above -1) the ground is soaked in a band above
// the waterline and the dirt layer (stones and litter) gathers around it.
//
// The pass list and keywords follow URP 17.3 Lit.shader. Textures, tile sizes and the
// calibration vectors are assigned by Tools/Labyrinth/Build World Materials, which resets
// every other property of the material to the default written below: tune the look here.
Shader "Labyrinth/Ground"
{
    Properties
    {
        [Header(Slabs (corridors))]
        [NoScaleOffset] _SlabAlbedo("Albedo", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _SlabNormal("Normal", 2D) = "bump" {}
        [NoScaleOffset] _SlabMask("Mask (AO, roughness, height)", 2D) = "white" {}
        _SlabTile("Metres per tile", Float) = 3.0
        _SlabColor("Average colour", Color) = (0.40, 0.41, 0.41, 1)
        _SlabSaturation("Saturation kept", Range(0, 1)) = 0.3
        [HideInInspector] _SlabCalibration("Calibration (normal tilt xy, average luminance z)", Vector) = (0, 0, 0.25, 0)
        _SlabWetSmoothness("Soaked smoothness", Range(0, 1)) = 0.8
        _ChamberEdge("Ragged edge of the cobbles at a doorway", Range(0, 1)) = 0.6

        [Header(Cobbles (chambers))]
        [NoScaleOffset] _CobbleAlbedo("Albedo", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _CobbleNormal("Normal", 2D) = "bump" {}
        [NoScaleOffset] _CobbleMask("Mask (AO, roughness, height)", 2D) = "white" {}
        _CobbleTile("Metres per tile", Float) = 2.0
        _CobbleColor("Average colour", Color) = (0.43, 0.44, 0.44, 1)
        _CobbleSaturation("Saturation kept", Range(0, 1)) = 0.35
        [HideInInspector] _CobbleCalibration("Calibration (normal tilt xy, average luminance z)", Vector) = (0, 0, 0.25, 0)

        [Header(Packed dirt)]
        [NoScaleOffset] _DirtAlbedo("Albedo", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _DirtNormal("Normal", 2D) = "bump" {}
        [NoScaleOffset] _DirtMask("Mask (AO, roughness, height)", 2D) = "white" {}
        _DirtTile("Metres per tile", Float) = 2.0
        _DirtColor("Average colour", Color) = (0.36, 0.33, 0.29, 1)
        _DirtSaturation("Saturation kept", Range(0, 1)) = 0.6
        [HideInInspector] _DirtCalibration("Calibration (normal tilt xy, average luminance z)", Vector) = (0, 0, 0.25, 0)
        _DirtAmount("Amount", Range(0, 1)) = 0.3
        _DirtInOpen("Extra in open chambers", Range(0, 1)) = 0.4

        [Header(Leaf litter)]
        [NoScaleOffset] _LeavesAlbedo("Albedo", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _LeavesNormal("Normal", 2D) = "bump" {}
        [NoScaleOffset] _LeavesMask("Mask (AO, roughness, height)", 2D) = "white" {}
        _LeavesTile("Metres per tile", Float) = 3.0
        _LeavesColor("Average colour", Color) = (0.29, 0.26, 0.22, 1)
        _LeavesSaturation("Saturation kept", Range(0, 1)) = 0.35
        [HideInInspector] _LeavesCalibration("Calibration (normal tilt xy, average luminance z)", Vector) = (0, 0, 0.25, 0)
        _LeavesAtWalls("Amount along the walls", Range(0, 1)) = 0.8
        _LeavesScatter("Amount scattered elsewhere", Range(0, 1)) = 0.15
        _LeavesCover("Carpet over the whole floor (forest lands)", Range(0, 1)) = 0

        [Header(Mud)]
        [NoScaleOffset] _MudAlbedo("Albedo", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _MudNormal("Normal", 2D) = "bump" {}
        [NoScaleOffset] _MudMask("Mask (AO, roughness, height)", 2D) = "white" {}
        _MudTile("Metres per tile", Float) = 1.3
        _MudColor("Average colour", Color) = (0.27, 0.24, 0.21, 1)
        _MudSaturation("Saturation kept", Range(0, 1)) = 0.7
        [HideInInspector] _MudCalibration("Calibration (normal tilt xy, average luminance z)", Vector) = (0, 0, 0.25, 0)
        _MudAmount("Amount", Range(0, 1)) = 0.25

        [Header(Soil under the grass)]
        _SoilColor("Tint over the mud and dirt it is made of", Color) = (0.80, 0.72, 0.62, 1)
        _SoilCover("Cover at full weight (below 1 the tallest stones break through)", Range(0, 1.5)) = 0.9
        _SoilEdge("Ragged edge", Range(0, 1)) = 0.6
        _SoilMoss("Moss on it", Range(0, 1)) = 0.55
        _SoilLeaves("Leaf litter on it", Range(0, 1)) = 0.45

        [Header(Moss in the joints)]
        _JointMossColor("Colour", Color) = (0.30, 0.37, 0.18, 1)
        _JointMoss("Amount", Range(0, 1)) = 0.5

        [Header(Water)]
        _PuddleLevel("Puddle level when soaked", Range(0, 1)) = 0.40
        _PuddleColor("Puddle colour", Color) = (0.10, 0.11, 0.10, 1)
        _PuddleSmoothness("Puddle smoothness", Range(0, 1)) = 0.95
        _WetDarkening("Albedo of soaked ground", Range(0.2, 1)) = 0.6
        _WetSmoothness("Soaked smoothness (cobbles, dirt, mud, leaves)", Vector) = (0.7, 0.4, 0.75, 0.5)
        _BasinTint("Tint of the stone under the water of a cistern", Color) = (0.80, 0.90, 0.68, 1)

        [Header(Standing water of a land)]
        _WaterLine("Height of the standing water above the floor (below -1: none)", Float) = -10
        _WaterLineBand("Height of the soaked band above it (m)", Range(0.01, 0.5)) = 0.12
        _ShoreStones("Stony, littered mud around the waterline", Range(0, 1)) = 0

        [Header(Glowing veins (Glebia only))]
        [NoScaleOffset] _VeinEmissive("Vein emissive map", 2D) = "black" {}
        _VeinTile("Metres per tile", Float) = 3.0
        [HDR] _VeinColor("Glow colour (multiplied)", Color) = (0, 0, 0, 1)
        _VeinIntensity("Intensity (0 = none)", Range(0, 4)) = 0

        [Header(Variation and light)]
        _NormalStrength("Normal strength", Range(0, 3)) = 1.0
        _MacroVariation("Large-scale brightness variation", Range(0, 0.5)) = 0.15
        _SkyOcclusionFloor("Ambient light left where no sky is visible", Range(0, 1)) = 0.36
        _OcclusionStrength("Texture occlusion strength", Range(0, 1)) = 1.0
        _EdgeOcclusion("Ambient light left at a wall foot", Range(0, 1)) = 0.7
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

            #define LABYRINTH_VERTEX_EXTRA
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/LabyrinthCommon.hlsl"
            #include "Include/LabyrinthGroundInput.hlsl"
            #include "Include/LabyrinthGroundSurface.hlsl"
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
            #include "Include/LabyrinthGroundInput.hlsl"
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
            #include "Include/LabyrinthGroundInput.hlsl"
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
            #include "Include/LabyrinthGroundInput.hlsl"
            #include "Include/LabyrinthDepthPasses.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
