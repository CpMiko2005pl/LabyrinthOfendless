using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// The cubemap that puddles and wet stone reflect. The sky shader is drawn straight into
    /// its faces (no camera, no scene), one small face every few frames, and the mip chain
    /// is rebuilt when a round is complete. The sky changes over minutes, so a round that
    /// takes a fraction of a second is never seen, and no frame pays for more than one face
    /// of 128 x 128 pixels.
    /// </summary>
    public sealed class SkyReflection : IDisposable
    {
        /// <summary>Edge of a face in pixels. Rough stone reads the blurred mips anyway.</summary>
        public const int FaceSize = 128;

        /// <summary>A face is drawn every this many frames.</summary>
        public const int FramesPerFace = 3;

        private const int FaceCount = 6;

        // Centre, +s (right in the image) and +t (down) of each face, in the order of CubemapFace.
        private static readonly Vector3[] s_forward =
        {
            Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back
        };

        private static readonly Vector3[] s_right =
        {
            Vector3.back, Vector3.forward, Vector3.right, Vector3.right, Vector3.right, Vector3.left
        };

        private static readonly Vector3[] s_down =
        {
            Vector3.down, Vector3.down, Vector3.forward, Vector3.back, Vector3.down, Vector3.down
        };

        private readonly RenderTexture _cubemap;
        private readonly Material _material;
        private readonly CommandBuffer _commands;
        private readonly MaterialPropertyBlock _block;
        private int _nextFace;
        private int _frame;

        public SkyReflection(Shader skyCubeShader)
        {
            _cubemap = new RenderTexture(FaceSize, FaceSize, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "LabyrinthSkyReflection",
                dimension = TextureDimension.Cube,
                useMipMap = true,
                autoGenerateMips = false,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            _cubemap.Create();

            _material = new Material(skyCubeShader)
            {
                name = "LabyrinthSkyCubeFace",
                hideFlags = HideFlags.HideAndDontSave,
            };
            _commands = new CommandBuffer { name = "Labyrinth Sky Reflection" };
            _block = new MaterialPropertyBlock();
        }

        /// <summary>The cubemap. Assign it to RenderSettings.customReflectionTexture.</summary>
        public RenderTexture Cubemap => _cubemap;

        /// <summary>Draws all six faces now. Use after a jump in the time of day.</summary>
        public void RenderAll()
        {
            for (int face = 0; face < FaceCount; face++)
            {
                RenderFace(face);
            }

            _cubemap.GenerateMips();
            _nextFace = 0;
            _frame = 0;
        }

        /// <summary>Call once per frame: draws the next face when its turn comes.</summary>
        public void Tick()
        {
            _frame++;
            if (_frame < FramesPerFace)
            {
                return;
            }

            _frame = 0;
            RenderFace(_nextFace);
            _nextFace++;
            if (_nextFace >= FaceCount)
            {
                _nextFace = 0;
                _cubemap.GenerateMips();
            }
        }

        private void RenderFace(int face)
        {
            if (!_cubemap.IsCreated())
            {
                _cubemap.Create();
            }

            _block.SetVector(EnvironmentShaderIds.FaceForward, s_forward[face]);
            _block.SetVector(EnvironmentShaderIds.FaceRight, s_right[face]);
            _block.SetVector(EnvironmentShaderIds.FaceDown, s_down[face]);

            RenderTexture previous = RenderTexture.active;
            _commands.Clear();
            _commands.SetRenderTarget(new RenderTargetIdentifier(_cubemap), 0, (CubemapFace)face);
            _commands.DrawProcedural(Matrix4x4.identity, _material, 0, MeshTopology.Triangles, 3, 1, _block);
            Graphics.ExecuteCommandBuffer(_commands);
            RenderTexture.active = previous;
        }

        public void Dispose()
        {
            _commands.Release();
            if (_cubemap != null)
            {
                _cubemap.Release();
                UnityEngine.Object.Destroy(_cubemap);
            }

            if (_material != null)
            {
                UnityEngine.Object.Destroy(_material);
            }
        }
    }
}
