using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Materials of the vegetation. The vegetation system loads the asset at
    /// <see cref="ResourcePath"/> inside a Resources folder; while it is missing or incomplete
    /// nothing is planted. The asset and its materials are made by the menu item
    /// Tools/Labyrinth/Build Foliage Materials.
    /// </summary>
    [CreateAssetMenu(fileName = ResourceName, menuName = "Labyrinth/Foliage Visual Settings")]
    public sealed class FoliageVisualSettings : ScriptableObject
    {
        /// <summary>File name of the asset, without extension.</summary>
        public const string ResourceName = "FoliageVisualSettings";

        /// <summary>What the vegetation passes to Resources.Load: the asset lies in Resources/World.</summary>
        public const string ResourcePath = "World/" + ResourceName;

        [SerializeField] private Material _ivyMaterial;
        [SerializeField] private Material _grassMaterial;
        [SerializeField] private Material _fernMaterial;
        [SerializeField] private Material _reedMaterial;

        public Material IvyMaterial { get => _ivyMaterial; set => _ivyMaterial = value; }

        public Material GrassMaterial { get => _grassMaterial; set => _grassMaterial = value; }

        public Material FernMaterial { get => _fernMaterial; set => _fernMaterial = value; }

        /// <summary>
        /// Reeds in and beside the standing water of the lands that have it. Optional: while it
        /// is missing no reeds grow, and the rest of the vegetation does not wait for it.
        /// </summary>
        public Material ReedMaterial { get => _reedMaterial; set => _reedMaterial = value; }

        /// <summary>True when every material is assigned.</summary>
        public bool IsComplete => _ivyMaterial != null && _grassMaterial != null && _fernMaterial != null;
    }
}
