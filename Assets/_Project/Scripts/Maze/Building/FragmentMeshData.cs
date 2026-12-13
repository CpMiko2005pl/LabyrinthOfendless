using UnityEngine;

namespace LabyrinthOfEndless.Maze.Building
{
    /// <summary>
    /// The vertices of one fragment's wall, ground and water meshes, filled by
    /// <see cref="FragmentMeshBuilder.Fill"/> (on any thread) and handed to meshes on the main
    /// thread. Instances are meant to be pooled: their lists keep their capacity.
    /// </summary>
    public sealed class FragmentMeshData
    {
        internal readonly MeshBuffer Crowns = new MeshBuffer();
        internal readonly MeshBuffer Walls = new MeshBuffer();
        internal readonly MeshBuffer Ground = new MeshBuffer();
        internal readonly MeshBuffer Water = new MeshBuffer();

        // Visual LOD only. Keep the existing totals for the persistent base geometry.
        public int CrownTriangleCount => Crowns.TriangleCount;

        public void ApplyCrowns(Mesh mesh)
        {
            Crowns.ApplyTo(mesh);
        }

        public bool HasWalls => !Walls.IsEmpty;

        public bool HasGround => !Ground.IsEmpty;

        /// <summary>True when the fragment has standing water (lands with flooded floors).</summary>
        public bool HasWater => !Water.IsEmpty;

        public int VertexCount => Walls.VertexCount + Ground.VertexCount + Water.VertexCount;

        public int TriangleCount => Walls.TriangleCount + Ground.TriangleCount + Water.TriangleCount;

        /// <summary>Replaces the content of a mesh with the walls. Main thread only.</summary>
        public void ApplyWalls(Mesh mesh)
        {
            Walls.ApplyTo(mesh);
        }

        /// <summary>Replaces the content of a mesh with the water surface. Main thread only.</summary>
        public void ApplyWater(Mesh mesh)
        {
            Water.ApplyTo(mesh);
        }

        /// <summary>Replaces the content of a mesh with the ground. Main thread only.</summary>
        public void ApplyGround(Mesh mesh)
        {
            Ground.ApplyTo(mesh);
        }
    }
}
