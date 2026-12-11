using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Materials for the generated maze. The world loads the asset named
    /// <see cref="ResourceName"/> from a Resources folder; while it is missing, or a slot is
    /// empty, a neutral grey material is used instead.
    /// </summary>
    [CreateAssetMenu(fileName = ResourceName, menuName = "Labyrinth/Maze Visual Settings")]
    public sealed class MazeVisualSettings : ScriptableObject
    {
        /// <summary>Name to give the asset, and the name the world passes to Resources.Load.</summary>
        public const string ResourceName = "MazeVisualSettings";

        [SerializeField] private Material _wallMaterial;
        [SerializeField] private Material _groundMaterial;

        /// <summary>Material of the wall meshes (layer Wall).</summary>
        public Material WallMaterial { get => _wallMaterial; set => _wallMaterial = value; }

        /// <summary>Material of the ground meshes (layer Ground).</summary>
        public Material GroundMaterial { get => _groundMaterial; set => _groundMaterial = value; }
    }
}
