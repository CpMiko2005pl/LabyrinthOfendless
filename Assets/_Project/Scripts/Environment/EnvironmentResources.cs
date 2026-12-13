using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// The shaders and the noise texture the environment builds its materials from. The
    /// asset lies in a Resources folder so a build includes them; it is made by the menu
    /// item Tools/Labyrinth/Environment/Apply Render Setup. While it is missing (in the
    /// Editor) the shaders are found by name.
    /// </summary>
    public sealed class EnvironmentResources : ScriptableObject
    {
        /// <summary>File name of the asset, without extension.</summary>
        public const string ResourceName = "EnvironmentResources";

        /// <summary>What Resources.Load takes: the asset lies in Resources/Environment.</summary>
        public const string ResourcePath = "Environment/" + ResourceName;

        public const string SkyShaderName = "Labyrinth/Sky";
        public const string SkyCubeShaderName = "Hidden/Labyrinth/Sky Cube Face";
        public const string FogShaderName = "Hidden/Labyrinth/Fog";

        [SerializeField] private Shader _skyShader;
        [SerializeField] private Shader _skyCubeShader;
        [SerializeField] private Shader _fogShader;
        [SerializeField] private Texture2D _noise;
        [SerializeField] private Material _glebiaSky;

        /// <summary>The skybox shader, Labyrinth/Sky.</summary>
        public Shader SkyShader { get => _skyShader; set => _skyShader = value; }

        /// <summary>Draws the sky into the faces of the reflection cubemap.</summary>
        public Shader SkyCubeShader { get => _skyCubeShader; set => _skyCubeShader = value; }

        /// <summary>The full-screen fog pass.</summary>
        public Shader FogShader { get => _fogShader; set => _fogShader = value; }

        /// <summary>The tiling 4-channel world noise (T_World_Noise) that shapes clouds and fog banks.</summary>
        public Texture2D Noise { get => _noise; set => _noise = value; }

        /// <summary>
        /// The fixed, wrong sky of Głębia (docs/krainy/glebia.md §2): a panoramic skybox
        /// material that replaces the procedural sky in that land only. Null when the
        /// asset has none; the procedural sky then stays everywhere.
        /// </summary>
        public Material GlebiaSky { get => _glebiaSky; set => _glebiaSky = value; }

        /// <summary>
        /// Loads the asset. Without it, returns a temporary object whose shaders are found
        /// by name and whose noise is flat grey: the sky then has no cloud shapes.
        /// </summary>
        public static EnvironmentResources Load()
        {
            EnvironmentResources resources = Resources.Load<EnvironmentResources>(ResourcePath);
            if (resources == null)
            {
                resources = CreateInstance<EnvironmentResources>();
                resources.hideFlags = HideFlags.HideAndDontSave;
                Debug.LogWarning("[Environment] Resources/" + ResourcePath + " is missing. Run Tools/Labyrinth/Environment/Apply Render Setup.");
            }

            if (resources._skyShader == null)
            {
                resources._skyShader = Shader.Find(SkyShaderName);
            }

            if (resources._skyCubeShader == null)
            {
                resources._skyCubeShader = Shader.Find(SkyCubeShaderName);
            }

            if (resources._fogShader == null)
            {
                resources._fogShader = Shader.Find(FogShaderName);
            }

            return resources;
        }
    }
}
