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

        /// <summary>Material of the wall meshes (layer Wall).</summary>
        public Material WallMaterial { get => _wallMaterial; set => _wallMaterial = value; }

        /// <summary>Material of the ground meshes (layer Ground).</summary>
        public Material GroundMaterial { get => _groundMaterial; set => _groundMaterial = value; }
    }
}
