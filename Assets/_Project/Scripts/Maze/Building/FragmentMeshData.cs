using UnityEngine;

namespace LabyrinthOfEndless.Maze.Building
{
    /// <summary>
    /// The vertices of one fragment's wall and ground meshes, filled by
    /// <see cref="FragmentMeshBuilder.Fill"/> (on any thread) and handed to meshes on the main
    /// thread. Instances are meant to be pooled: their lists keep their capacity.
    /// </summary>
    public sealed class FragmentMeshData
    {
        internal readonly MeshBuffer Walls = new MeshBuffer();
        internal readonly MeshBuffer Ground = new MeshBuffer();

        public bool HasWalls => !Walls.IsEmpty;

        public bool HasGround => !Ground.IsEmpty;

        public int VertexCount => Walls.VertexCount + Ground.VertexCount;

        public int TriangleCount => Walls.TriangleCount + Ground.TriangleCount;

        /// <summary>Replaces the content of a mesh with the walls. Main thread only.</summary>
        public void ApplyWalls(Mesh mesh)
        {
            Walls.ApplyTo(mesh);
        }

        /// <summary>Replaces the content of a mesh with the ground. Main thread only.</summary>
        public void ApplyGround(Mesh mesh)
        {
            Ground.ApplyTo(mesh);
        }
    }
}
