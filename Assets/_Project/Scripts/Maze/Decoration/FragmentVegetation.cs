using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// The vegetation of one built fragment: up to three meshes (ivy, grass, ferns) on child
    /// objects of the fragment's Vegetation object. It has no colliders, so neither physics
    /// nor the NavMesh know about it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FragmentVegetation : MonoBehaviour
    {
        private readonly List<Mesh> _meshes = new List<Mesh>(3);

        /// <summary>Fragment coordinates inside the region.</summary>
        public Vector2Int Coordinates { get; private set; }

        public MeshRenderer IvyRenderer { get; private set; }

        public MeshRenderer GrassRenderer { get; private set; }

        public MeshRenderer FernRenderer { get; private set; }

        public int IvyTriangles { get; private set; }

        public int GrassTriangles { get; private set; }

        public int FernTriangles { get; private set; }

        public int VertexCount { get; private set; }

        /// <summary>World-space box around everything that grows here.</summary>
        public Bounds WorldBounds { get; private set; }

        internal void Initialize(Vector2Int coordinates, FoliageMeshData ivy, FoliageMeshData grass, FoliageMeshData ferns,
            FoliageVisualSettings materials, bool ivyCastsShadows)
        {
            Coordinates = coordinates;
            WorldBounds = new Bounds(transform.position, Vector3.zero);

            IvyRenderer = CreatePart("Ivy", ivy, materials.IvyMaterial, ivyCastsShadows);
            GrassRenderer = CreatePart("Grass", grass, materials.GrassMaterial, false);
            FernRenderer = CreatePart("Ferns", ferns, materials.FernMaterial, false);

            IvyTriangles = ivy.TriangleCount;
            GrassTriangles = grass.TriangleCount;
            FernTriangles = ferns.TriangleCount;
            VertexCount = ivy.VertexCount + grass.VertexCount + ferns.VertexCount;
        }

        private MeshRenderer CreatePart(string partName, FoliageMeshData data, Material material, bool castShadows)
        {
            if (data.IsEmpty)
            {
                return null;
            }

            var mesh = new Mesh { name = $"{partName} {Coordinates.x},{Coordinates.y}" };
            data.ApplyTo(mesh);
            _meshes.Add(mesh);

            var part = new GameObject(partName);
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;

            var partRenderer = part.AddComponent<MeshRenderer>();
            partRenderer.sharedMaterial = material;
            partRenderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            partRenderer.receiveShadows = true;
            partRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;

            Bounds bounds = partRenderer.bounds;
            Bounds all = WorldBounds;
            if (all.size == Vector3.zero)
            {
                all = bounds;
            }
            else
            {
                all.Encapsulate(bounds);
            }

            WorldBounds = all;
            return partRenderer;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _meshes.Count; i++)
            {
                if (_meshes[i] != null)
                {
                    Destroy(_meshes[i]);
                }
            }

            _meshes.Clear();
        }
    }
}
