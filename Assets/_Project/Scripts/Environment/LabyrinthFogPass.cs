using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// Draws the fog over every opaque pixel right after the skybox: one full-screen
    /// triangle with Hidden/Labyrinth/Fog, alpha-blended onto the camera colour, reading the
    /// camera depth texture. Transparent objects come later and fog themselves
    /// (Shaders/Include/LabyrinthFog.hlsl).
    /// </summary>
    internal sealed class LabyrinthFogPass : ScriptableRenderPass
    {
        private const string Name = "Labyrinth Fog";

        private static readonly int s_blitScaleBias = Shader.PropertyToID("_BlitScaleBias");
        private static readonly int s_cameraDepthTexture = Shader.PropertyToID("_CameraDepthTexture");
        private static readonly MaterialPropertyBlock s_block = new MaterialPropertyBlock();

        private Material _material;

        public LabyrinthFogPass()
        {
            profilingSampler = new ProfilingSampler(Name);
            renderPassEvent = RenderPassEvent.AfterRenderingSkybox;
            // The shader reads _CameraDepthTexture; this makes URP provide it.
            ConfigureInput(ScriptableRenderPassInput.Depth);
            // Blend onto URP's own colour texture, never straight onto the back buffer.
            requiresIntermediateTexture = true;
        }

        public void Setup(Material material)
        {
            _material = material;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (_material == null)
            {
                return;
            }

            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            TextureHandle color = resources.activeColorTexture;
            TextureHandle depth = resources.cameraDepthTexture;
            if (!color.IsValid() || !depth.IsValid())
            {
                return;
            }

            using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass(Name, out PassData passData, profilingSampler))
            {
                passData.Material = _material;
                passData.Depth = depth;

                builder.UseTexture(depth, AccessFlags.Read);
                // The fog is blended over what is there, so the target is kept, not discarded.
                builder.SetRenderAttachment(color, 0, AccessFlags.Write);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) => Execute(data, context));
            }
        }

        private static void Execute(PassData data, RasterGraphContext context)
        {
            s_block.Clear();
            s_block.SetTexture(s_cameraDepthTexture, data.Depth);
            // Blit.hlsl scales the UVs of the full-screen triangle with this.
            s_block.SetVector(s_blitScaleBias, new Vector4(1f, 1f, 0f, 0f));
            context.cmd.DrawProcedural(Matrix4x4.identity, data.Material, 0, MeshTopology.Triangles, 3, 1, s_block);
        }

        private sealed class PassData
        {
            public Material Material;
            public TextureHandle Depth;
        }
    }
}
