using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Maze.Landmarks
{
    /// <summary>One landmark in the scene: its own mesh, renderer, collider and NavMesh obstacle. Pooled by <see cref="LandmarkSystem"/>.</summary>
    internal sealed class LandmarkObject
    {
        public GameObject GameObject;
        public Transform Transform;
        public Mesh Mesh;
        public MeshRenderer Renderer;
        public BoxCollider Box;
        public CapsuleCollider Capsule;
        public NavMeshObstacle Obstacle;
        public bool IsTower;
        public int Triangles;
    }
}
