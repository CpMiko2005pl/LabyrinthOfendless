using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Generation;
using Unity.AI.Navigation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// One built fragment of the maze: 8 x 8 nodes. Sits on the fragment's root object, whose
    /// origin is the fragment's minimum corner; the Walls and Ground objects are its children.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MazeFragment : MonoBehaviour
    {
        private const int NotWalkableArea = 1;

        /// <summary>Fragment coordinates inside the region.</summary>
        public Vector2Int Coordinates { get; private set; }

        public RectInt NodeRange { get; private set; }

        public RectInt TileRange { get; private set; }

        /// <summary>Seed for anything random that belongs to this fragment.</summary>
        public int Seed { get; private set; }

        /// <summary>The object that carries the wall mesh, on the Wall layer. Null if the fragment has no walls.</summary>
        public GameObject Walls { get; private set; }

        /// <summary>The object that carries the ground mesh, on the Ground layer. Null if the fragment has no floor.</summary>
        public GameObject Ground { get; private set; }

        public MeshRenderer WallsRenderer { get; private set; }

        public MeshRenderer GroundRenderer { get; private set; }

        public Mesh WallsMesh { get; private set; }

        public Mesh GroundMesh { get; private set; }

        public int TriangleCount { get; private set; }

        public int VertexCount { get; private set; }

        internal void Initialize(RegionData region, Vector2Int coordinates, Mesh wallsMesh, Mesh groundMesh, Material wallMaterial, Material groundMaterial)
        {
            Coordinates = coordinates;
            NodeRange = region.GetFragmentNodeRange(coordinates.x, coordinates.y);
            TileRange = region.GetFragmentTileRange(coordinates.x, coordinates.y);
            Seed = region.GetFragmentSeed(coordinates.x, coordinates.y);
            WallsMesh = wallsMesh;
            GroundMesh = groundMesh;

            if (wallsMesh != null)
            {
                Walls = CreatePart("Walls", GameLayers.Wall, wallsMesh, wallMaterial, out MeshRenderer wallsRenderer);
                WallsRenderer = wallsRenderer;

                // Walls block the NavMesh but nobody walks on top of them.
                var modifier = Walls.AddComponent<NavMeshModifier>();
                modifier.overrideArea = true;
                modifier.area = NotWalkableArea;
            }

            if (groundMesh != null)
            {
                Ground = CreatePart("Ground", GameLayers.Ground, groundMesh, groundMaterial, out MeshRenderer groundRenderer);
                GroundRenderer = groundRenderer;
            }
        }

        private GameObject CreatePart(string partName, int layer, Mesh mesh, Material material, out MeshRenderer partRenderer)
        {
            var part = new GameObject(partName) { layer = layer };
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            partRenderer = part.AddComponent<MeshRenderer>();
            partRenderer.sharedMaterial = material;
            part.AddComponent<MeshCollider>().sharedMesh = mesh;

            TriangleCount += (int)(mesh.GetIndexCount(0) / 3);
            VertexCount += mesh.vertexCount;
            return part;
        }

        private void OnDestroy()
        {
            if (WallsMesh != null)
            {
                Destroy(WallsMesh);
            }

            if (GroundMesh != null)
            {
                Destroy(GroundMesh);
            }
        }
    }
}
