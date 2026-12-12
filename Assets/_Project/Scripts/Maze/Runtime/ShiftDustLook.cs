using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// The material of the Shift's dust (<see cref="ShiftDust"/>). A build takes along only the
    /// shaders and variants that some asset uses, so the material lives as an asset in a
    /// Resources folder (<see cref="MaterialResource"/>, made by the editor menu
    /// Tools/Labyrinth/Build/Build Shift Dust Material from <see cref="Configure"/>); without it,
    /// as in a fresh checkout, the dust makes the same material at run time.
    /// </summary>
    public static class ShiftDustLook
    {
        /// <summary>Resources path of the material asset.</summary>
        public const string MaterialResource = "M_ShiftDust";

        /// <summary>Where the editor keeps that asset.</summary>
        public const string MaterialAssetPath = "Assets/_Project/VFX/Resources/M_ShiftDust.mat";

        public const string TextureResource = "shift_dust_2x2";
        public const string ShaderName = "Universal Render Pipeline/Particles/Simple Lit";
        public const string FallbackShaderName = "Universal Render Pipeline/Particles/Lit";

        // Light, unsaturated grey of crushed limestone; the light of the scene does the rest.
        public static readonly Color Tint = new Color(0.82f, 0.82f, 0.81f, 1f);

        /// <summary>A material of its own for the dust: the asset's copy, or one made now.</summary>
        public static Material Create()
        {
            var asset = Resources.Load<Material>(MaterialResource);
            if (asset != null)
            {
                return new Material(asset) { name = "Shift dust" };
            }

            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                shader = Shader.Find(FallbackShaderName);
            }

            if (shader == null)
            {
                return null;
            }

            var material = new Material(shader) { name = "Shift dust" };
            Configure(material, Resources.Load<Texture2D>(TextureResource));
            return material;
        }

        /// <summary>Soft, alpha-blended, lit by the scene and in its shadows, no glow.</summary>
        public static void Configure(Material material, Texture2D texture)
        {
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Tint);
            material.SetColor("_EmissionColor", Color.black);
            material.DisableKeyword("_EMISSION");
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_ReceiveShadows", 1f);
            material.DisableKeyword("_RECEIVE_SHADOWS_OFF");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
