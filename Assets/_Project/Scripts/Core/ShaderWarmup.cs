using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// Shader variants that a land uses for the first time deep into a run (Glebia's
    /// panorama sky, its emissive vein stone, the wall and ground shaders in their
    /// shadowed, occluded form) must not be created on the render thread in the middle
    /// of a frame: in the player build that cost 1193.84 ms and 722.01 ms in region
    /// (0,16) of the first deep march, with about 0.1 ms of measured world work.
    /// The variants live in one <see cref="ShaderVariantCollection"/> asset under
    /// Resources (built by the editor menu "Tools/Labyrinth/Build Shader Warmup
    /// Collection", never written by hand) and are warmed once while the black
    /// loading camera of <c>PlayerBootstrap</c> is up, before the menu is used.
    /// </summary>
    public static class ShaderWarmup
    {
        /// <summary>Resources path of the collection asset built by the editor builder.</summary>
        public const string CollectionResourcePath = "ShaderWarmup/GlebiaVariants";

        // The renderer state the forward pass of the lit labyrinth shaders is drawn
        // with in this game (PC renderer: cascaded main-light shadows at the highest
        // soft quality, screen-space occlusion, per-object additional lights). A
        // variant warmed without these keywords is not the variant the first Glebia
        // frame would otherwise have to create.
        private static readonly string[][] RendererKeywordSets =
        {
            new string[0],
            new[] { "_MAIN_LIGHT_SHADOWS_CASCADE", "_SHADOWS_SOFT_HIGH", "_SCREEN_SPACE_OCCLUSION" },
            new[] { "_MAIN_LIGHT_SHADOWS_CASCADE", "_SHADOWS_SOFT_HIGH", "_SCREEN_SPACE_OCCLUSION", "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS" },
        };

        private static bool s_warmed;

        /// <summary>
        /// Builds a collection holding, for every material, its own keyword variant
        /// plus the renderer keyword sets above that the material's shader declares.
        /// Keywords a shader does not declare are dropped, and duplicates collapse,
        /// so a skybox material contributes only its own variant.
        /// </summary>
        public static ShaderVariantCollection BuildCollection(IEnumerable<Material> materials)
        {
            var collection = new ShaderVariantCollection { name = "GlebiaVariants" };
            var seen = new HashSet<string>();
            if (materials == null) return collection;

            foreach (Material material in materials)
            {
                if (material == null || material.shader == null) continue;
                Shader shader = material.shader;
                PassType passType = ForwardPassType(shader);

                foreach (string[] rendererSet in RendererKeywordSets)
                {
                    var keywords = new List<string>();
                    foreach (string keyword in material.shaderKeywords)
                        if (!keywords.Contains(keyword) && Declares(shader, keyword)) keywords.Add(keyword);
                    foreach (string keyword in rendererSet)
                        if (!keywords.Contains(keyword) && Declares(shader, keyword)) keywords.Add(keyword);

                    string key = shader.name + "|" + string.Join(",", keywords);
                    if (!seen.Add(key)) continue;
                    try
                    {
                        collection.Add(new ShaderVariantCollection.ShaderVariant(shader, passType, keywords.ToArray()));
                    }
                    catch (System.ArgumentException)
                    {
                        // A keyword combination the shader declares across its passes
                        // but not in this one: not a variant that can ever be drawn.
                    }
                }
            }

            return collection;
        }

        // URP draws its forward passes as ScriptableRenderPipeline passes; a built-in
        // shader (the panorama skybox) has no such pass and falls back to Normal.
        private static PassType ForwardPassType(Shader shader)
        {
            try
            {
                var unused = new ShaderVariantCollection.ShaderVariant(shader, PassType.ScriptableRenderPipeline);
                return PassType.ScriptableRenderPipeline;
            }
            catch (System.ArgumentException)
            {
                return PassType.Normal;
            }
        }

        private static bool Declares(Shader shader, string keyword)
        {
            // Global multi_compile keywords are declared in the shader itself, so the
            // shader's keyword space names every keyword a variant of it may carry.
            try
            {
                foreach (var declared in shader.keywordSpace.keywords)
                    if (declared.name == keyword) return true;
            }
            catch (System.Exception)
            {
                return false;
            }

            return false;
        }

        /// <summary>
        /// Loads the preloaded collection and warms it once per process. Returns the
        /// warm-up time in milliseconds, or -1 when there is nothing to warm.
        /// </summary>
        public static float WarmUpPreloaded()
        {
            if (s_warmed) return 0f;
            s_warmed = true;

            ShaderVariantCollection collection = Resources.Load<ShaderVariantCollection>(CollectionResourcePath);
            if (collection == null) return -1f;

            var watch = Stopwatch.StartNew();
            collection.WarmUp();
            watch.Stop();
            float milliseconds = (float)watch.Elapsed.TotalMilliseconds;
            UnityEngine.Debug.Log(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "[ShaderWarmup] Warmed {0} variants of {1} shaders in {2:F1} ms.",
                collection.variantCount, collection.shaderCount, milliseconds));
            return milliseconds;
        }
    }
}
