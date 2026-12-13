using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// The two materials the world puts on its meshes: taken from the
    /// <see cref="MazeVisualSettings"/> asset when there is one, plain grey otherwise.
    /// </summary>
    internal sealed class MazeMaterialSet
    {
        private readonly List<Material> _owned = new List<Material>(2);

        private MazeMaterialSet()
        {
        }

        public Material Wall { get; private set; }

        public Material Ground { get; private set; }

        /// <summary>The standing water of the lands that have it; null when the asset has none.</summary>
        public Material StandingWater { get; private set; }

        /// <summary>The ground of the lands with standing water; null when the asset has none.</summary>
        public Material WetGround { get; private set; }

        /// <summary>Ground of the dry lands (dry leaf litter); null when the settings have none.</summary>
        public Material DryGround { get; private set; }

        /// <summary>Ground of the ash land, Popielisko (ash over charred earth); null when the settings have none.</summary>
        public Material AshGround { get; private set; }

        /// <summary>The asset the materials came from; null when there is none.</summary>
        public MazeVisualSettings Settings { get; private set; }

        /// <summary>True when at least one material is the grey stand-in.</summary>
        public bool UsesFallback => _owned.Count > 0;

        public static MazeMaterialSet Resolve()
        {
            var set = new MazeMaterialSet();
            MazeVisualSettings settings = Resources.Load<MazeVisualSettings>(MazeVisualSettings.ResourcePath);
            if (settings != null)
            {
                set.Wall = settings.WallMaterial;
                set.Ground = settings.GroundMaterial;
                set.StandingWater = settings.StandingWaterMaterial;
                set.WetGround = settings.WetGroundMaterial;
                set.DryGround = settings.DryGroundMaterial;
                set.AshGround = settings.AshGroundMaterial;
                set.Settings = settings;
            }

            if (set.Wall == null)
            {
                set.Wall = set.CreateFallback("Maze Wall (fallback)", new Color(0.56f, 0.55f, 0.53f));
            }

            if (set.Ground == null)
            {
                set.Ground = set.CreateFallback("Maze Ground (fallback)", new Color(0.33f, 0.34f, 0.31f));
            }

            return set;
        }

        /// <summary>Destroys the stand-in materials this set created.</summary>
        public void Release()
        {
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null)
                {
                    Object.Destroy(_owned[i]);
                }
            }

            _owned.Clear();
        }

        private Material CreateFallback(string name, Color color)
        {
            Shader shader = null;
            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline != null)
            {
                shader = pipeline.defaultShader;
            }

            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }

            // No "Standard" fallback: that built-in shader is not part of a URP build.
            var material = new Material(shader) { name = name, color = color };
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.05f);
            }

            _owned.Add(material);
            return material;
        }
    }
}
