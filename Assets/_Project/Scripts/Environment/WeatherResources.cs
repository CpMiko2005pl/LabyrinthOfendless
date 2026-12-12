using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// What the weather draws and plays: the rain and smoke shaders, their textures and the
    /// sounds of rain and thunder. The asset lies in a Resources folder so a build includes
    /// it; the menu item Tools/Labyrinth/Environment/Build Weather Assets fills it in. While it
    /// is missing (in the Editor) the shaders are found by name and the weather stays silent.
    /// </summary>
    public sealed class WeatherResources : ScriptableObject
    {
        /// <summary>File name of the asset, without extension.</summary>
        public const string ResourceName = "WeatherResources";

        /// <summary>What Resources.Load takes: the asset lies in Resources/Environment.</summary>
        public const string ResourcePath = "Environment/" + ResourceName;

        public const string RainShaderName = "Labyrinth/Rain";
        public const string SmokeShaderName = "Labyrinth/Smoke";
        public const string LeafShaderName = "Labyrinth/FallingLeaves";

        [SerializeField] private Shader _rainShader;
        [SerializeField] private Shader _smokeShader;
        [SerializeField] private Texture2D _rainStreaks;
        [SerializeField] private Texture2D _smokeFlipbook;
        [SerializeField] private Texture2D _smokePuffs;
        [SerializeField] private Shader _leafShader;
        [SerializeField] private Texture2D _fallingLeaves;
        [SerializeField] private Texture2D _fallingAsh;
        [SerializeField] private AudioClip _rainLight;
        [SerializeField] private AudioClip _rainHeavy;
        [SerializeField] private AudioClip[] _thunderClose = new AudioClip[0];
        [SerializeField] private AudioClip[] _thunderFar = new AudioClip[0];

        public Shader RainShader { get => _rainShader; set => _rainShader = value; }
        public Shader SmokeShader { get => _smokeShader; set => _smokeShader = value; }

        /// <summary>Eight falling drops rendered from water, side by side (T_RainStreaks).</summary>
        public Texture2D RainStreaks { get => _rainStreaks; set => _rainStreaks = value; }

        /// <summary>An 8 x 8 sequence of one wisp of smoke ageing (T_SmokeWisp_8x8).</summary>
        public Texture2D SmokeFlipbook { get => _smokeFlipbook; set => _smokeFlipbook = value; }

        /// <summary>Four big soft puffs, 2 x 2, for the plumes of far fires (T_SmokePuffs_2x2).</summary>
        public Texture2D SmokePuffs { get => _smokePuffs; set => _smokePuffs = value; }

        public Shader LeafShader { get => _leafShader; set => _leafShader = value; }

        /// <summary>Sixteen dry oak leaves, 4 x 4, colour and opacity (T_FallingLeaves_4x4, ambientCG Leaf Set 030).</summary>
        public Texture2D FallingLeaves { get => _fallingLeaves; set => _fallingLeaves = value; }

        /// <summary>Four ash flakes, 2 x 2, baked in Blender for Popielisko (falling_ash_2x2); drawn with the falling-leaves shader.</summary>
        public Texture2D FallingAsh { get => _fallingAsh; set => _fallingAsh = value; }

        /// <summary>Loop of light rain.</summary>
        public AudioClip RainLight { get => _rainLight; set => _rainLight = value; }

        /// <summary>Loop of heavy rain.</summary>
        public AudioClip RainHeavy { get => _rainHeavy; set => _rainHeavy = value; }

        /// <summary>Thunder of near strikes: a crack, then the roll.</summary>
        public AudioClip[] ThunderClose { get => _thunderClose; set => _thunderClose = value ?? new AudioClip[0]; }

        /// <summary>Thunder of far strikes: a low roll.</summary>
        public AudioClip[] ThunderFar { get => _thunderFar; set => _thunderFar = value ?? new AudioClip[0]; }

        /// <summary>Destroys an object the weather made for itself, in Play Mode or out of it (tests).</summary>
        internal static void Release(Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }

        /// <summary>Loads the asset, or a stand-in whose shaders are found by name and which has no textures or sounds.</summary>
        public static WeatherResources Load()
        {
            WeatherResources resources = Resources.Load<WeatherResources>(ResourcePath);
            if (resources == null)
            {
                resources = CreateInstance<WeatherResources>();
                resources.hideFlags = HideFlags.HideAndDontSave;
                Debug.LogWarning("[Weather] Resources/" + ResourcePath + " is missing. Run Tools/Labyrinth/Environment/Build Weather Assets.");
            }

            if (resources._rainShader == null)
            {
                resources._rainShader = Shader.Find(RainShaderName);
            }

            if (resources._smokeShader == null)
            {
                resources._smokeShader = Shader.Find(SmokeShaderName);
            }

            if (resources._leafShader == null)
            {
                resources._leafShader = Shader.Find(LeafShaderName);
            }

            return resources;
        }
    }
}
