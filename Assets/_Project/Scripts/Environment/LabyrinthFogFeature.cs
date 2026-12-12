using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// Renderer feature that adds the full-screen fog pass. It sits on the PC renderer
    /// (added by Tools/Labyrinth/Environment/Apply Render Setup) and does nothing unless an
    /// <see cref="AtmosphereSystem"/> is running, so other scenes, the Editor outside Play
    /// Mode and material previews are left alone.
    /// </summary>
    [DisallowMultipleRendererFeature("Labyrinth Fog")]
    public sealed class LabyrinthFogFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader _shader;

        private Material _material;
        private LabyrinthFogPass _pass;

        /// <summary>Hidden/Labyrinth/Fog. Serialised so a build includes the shader.</summary>
        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        public override void Create()
        {
            _pass = new LabyrinthFogPass();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!AtmosphereSystem.IsRunning)
            {
                return;
            }

            CameraType cameraType = renderingData.cameraData.cameraType;
            if (cameraType == CameraType.Preview || cameraType == CameraType.Reflection)
            {
                return;
            }

            if (!EnsureMaterial())
            {
                return;
            }

            _pass.Setup(_material);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
        }

        private bool EnsureMaterial()
        {
            if (_material != null)
            {
                return true;
            }

            Shader shader = _shader != null ? _shader : Shader.Find(EnvironmentResources.FogShaderName);
            if (shader == null)
            {
                return false;
            }

            _material = CoreUtils.CreateEngineMaterial(shader);
            return true;
        }
    }
}
