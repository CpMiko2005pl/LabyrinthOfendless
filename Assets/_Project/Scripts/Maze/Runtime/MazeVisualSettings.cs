using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Materials for the generated maze. The world loads the asset at
    /// <see cref="ResourcePath"/> inside a Resources folder; while it is missing, or a slot is
    /// empty, a neutral grey material is used instead. The asset and its materials are made by
    /// the menu item Tools/Labyrinth/Build World Materials.
    /// </summary>
    [CreateAssetMenu(fileName = ResourceName, menuName = "Labyrinth/Maze Visual Settings")]
    public sealed class MazeVisualSettings : ScriptableObject
    {
        /// <summary>File name of the asset, without extension.</summary>
        public const string ResourceName = "MazeVisualSettings";

        /// <summary>What the world passes to Resources.Load: the asset lies in Resources/World.</summary>
        public const string ResourcePath = "World/" + ResourceName;

        [SerializeField] private Material _wallMaterial;
        [SerializeField] private Material _groundMaterial;
        [SerializeField] private Material _standingWaterMaterial;
        [SerializeField] private Material _wetGroundMaterial;
        [SerializeField] private Material _dryGroundMaterial;
        [SerializeField] private Material _ashGroundMaterial;
        [SerializeField] private Texture2D _waterRipplesA;
        [SerializeField] private Texture2D _waterRipplesB;
        [SerializeField] private Texture2D _waterRainRings;
        [SerializeField] private Texture2D _waterDuckweed;
        [SerializeField] private Texture2D _waterLeaves;

        /// <summary>Material of the wall meshes (layer Wall).</summary>
        public Material WallMaterial { get => _wallMaterial; set => _wallMaterial = value; }

        /// <summary>Material of the ground meshes (layer Ground).</summary>
        public Material GroundMaterial { get => _groundMaterial; set => _groundMaterial = value; }

        /// <summary>
        /// Material of the standing water of the lands that have it (Labyrinth/Water); each land
        /// wears a copy changed by its profile. While it is missing no standing water is drawn.
        /// </summary>
        public Material StandingWaterMaterial { get => _standingWaterMaterial; set => _standingWaterMaterial = value; }

        /// <summary>
        /// Ground of the lands with standing water (Labyrinth/Ground with a wetter mud and a
        /// muddy, stony dirt); each such land wears a copy changed by its profile. While it is
        /// missing those lands use <see cref="GroundMaterial"/>.
        /// </summary>
        public Material WetGroundMaterial { get => _wetGroundMaterial; set => _wetGroundMaterial = value; }

        /// <summary>Fine ripples of all water, a tangent-space normal map (Labyrinth/Water, global _LabyrinthWaterRipplesA).</summary>
        /// <summary>Ground the dry lands start from: dry leaf litter and twiggy forest soil.</summary>
        public Material DryGroundMaterial { get => _dryGroundMaterial; set => _dryGroundMaterial = value; }

        /// <summary>Ground the ash land (Popielisko) starts from: grey-white ash over charred earth; while missing it uses <see cref="DryGroundMaterial"/>.</summary>
        public Material AshGroundMaterial { get => _ashGroundMaterial; set => _ashGroundMaterial = value; }

        public Texture2D WaterRipplesA { get => _waterRipplesA; set => _waterRipplesA = value; }

        /// <summary>Longer, wind-drawn ripples of all water, a tangent-space normal map.</summary>
        public Texture2D WaterRipplesB { get => _waterRipplesB; set => _waterRipplesB = value; }

        /// <summary>Rain rings: 30 frames of 256 px in an 8 x 4 atlas (the last two slots repeat the first two), rg = normal, b = height.</summary>
        public Texture2D WaterRainRings { get => _waterRainRings; set => _waterRainRings = value; }

        /// <summary>Duckweed floating on standing water: rgb = colour, a = cover.</summary>
        public Texture2D WaterDuckweed { get => _waterDuckweed; set => _waterDuckweed = value; }

        /// <summary>Fallen leaves floating on standing water: rgb = colour, a = cover.</summary>
        public Texture2D WaterLeaves { get => _waterLeaves; set => _waterLeaves = value; }
    }
}
