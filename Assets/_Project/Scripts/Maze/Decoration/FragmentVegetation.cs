using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// The vegetation of one built fragment: up to four meshes (ivy, grass, ferns, reeds) on child
    /// objects of the fragment's Vegetation object. It has no colliders, so neither physics
    /// nor the NavMesh know about it.
    /// <para>
    /// The object and its parts are made once and reused: when its fragment is released
    /// it goes back to the pool of the <see cref="VegetationSystem"/> and is filled again for
    /// another fragment. Only the meshes are new each time, because they are uploaded without
    /// a copy in main memory and such a mesh cannot be written again.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FragmentVegetation : MonoBehaviour
    {
        private const int PartCount = 4;

        private static readonly string[] s_partNames = { "Ivy", "Grass", "Ferns", "Reeds" };

        private readonly Mesh[] _meshes = new Mesh[PartCount];
        private readonly MeshRenderer[] _renderers = new MeshRenderer[PartCount];
        private readonly MeshFilter[] _filters = new MeshFilter[PartCount];
        private readonly bool[] _used = new bool[PartCount];
        private Bounds _localBounds;

        /// <summary>Fragment coordinates inside the region.</summary>
        public Vector2Int Coordinates { get; private set; }

        /// <summary>The ivy renderer, or null when no ivy grows here.</summary>
        public MeshRenderer IvyRenderer => _used[0] ? _renderers[0] : null;

        public MeshRenderer GrassRenderer => _used[1] ? _renderers[1] : null;

        public MeshRenderer FernRenderer => _used[2] ? _renderers[2] : null;

        /// <summary>The reeds of a land with standing water, or null where none grow.</summary>
        public MeshRenderer ReedRenderer => _used[3] ? _renderers[3] : null;

        public int IvyTriangles { get; private set; }

        public int GrassTriangles { get; private set; }

        public int FernTriangles { get; private set; }

        public int ReedTriangles { get; private set; }

        public int TriangleCount => IvyTriangles + GrassTriangles + FernTriangles + ReedTriangles;

        public int VertexCount { get; private set; }

        /// <summary>World-space box around everything that grows here.</summary>
        public Bounds WorldBounds => new Bounds(transform.position + _localBounds.center, _localBounds.size);

        /// <summary>Fills the object for a fragment. It must already be parented to the fragment's root.</summary>
        internal void Bind(Vector2Int coordinates, FoliageMeshData ivy, FoliageMeshData grass, FoliageMeshData ferns,
            FoliageMeshData reeds, FoliageVisualSettings materials, bool ivyCastsShadows)
        {
            Bind(coordinates, ivy, grass, ferns, reeds, materials.IvyMaterial, materials.GrassMaterial, materials.FernMaterial,
                materials.ReedMaterial, ivyCastsShadows);
        }

        /// <summary>Fills the object for a fragment with the materials of its land.</summary>
        internal void Bind(Vector2Int coordinates, FoliageMeshData ivy, FoliageMeshData grass, FoliageMeshData ferns,
            FoliageMeshData reeds, Material ivyMaterial, Material grassMaterial, Material fernMaterial, Material reedMaterial, bool ivyCastsShadows)
        {
            Coordinates = coordinates;
            _localBounds = new Bounds(Vector3.zero, Vector3.zero);
            bool any = false;

            SetPart(0, ivy, ivyMaterial, ivyCastsShadows, ref any);
            SetPart(1, grass, grassMaterial, false, ref any);
            SetPart(2, ferns, fernMaterial, false, ref any);
            SetPart(3, reedMaterial != null ? reeds : null, reedMaterial, false, ref any);

            IvyTriangles = ivy.TriangleCount;
            GrassTriangles = grass.TriangleCount;
            FernTriangles = ferns.TriangleCount;
            ReedTriangles = _used[3] ? reeds.TriangleCount : 0;
            VertexCount = ivy.VertexCount + grass.VertexCount + ferns.VertexCount + (_used[3] ? reeds.VertexCount : 0);
        }

        /// <summary>Empties the object before it goes back to the pool and frees its meshes.</summary>
        internal void Unbind()
        {
            for (int i = 0; i < PartCount; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].enabled = false;
                    _filters[i].sharedMesh = null;
                }

                DestroyMesh(i);
                _used[i] = false;
            }

            IvyTriangles = 0;
            GrassTriangles = 0;
            FernTriangles = 0;
            ReedTriangles = 0;
            VertexCount = 0;
        }

        private void SetPart(int index, FoliageMeshData data, Material material, bool castShadows, ref bool any)
        {
            if (data == null || data.IsEmpty)
            {
                _used[index] = false;
                if (_renderers[index] != null)
                {
                    _renderers[index].enabled = false;
                }

                return;
            }

            if (_renderers[index] == null)
            {
                var part = new GameObject(s_partNames[index]);
                part.transform.SetParent(transform, false);
                _filters[index] = part.AddComponent<MeshFilter>();
                MeshRenderer created = part.AddComponent<MeshRenderer>();
                created.receiveShadows = true;
                created.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                _renderers[index] = created;
            }

            DestroyMesh(index);
            var mesh = new Mesh { name = s_partNames[index] };
            data.ApplyTo(mesh);
            _meshes[index] = mesh;
            _filters[index].sharedMesh = mesh;
            MeshRenderer partRenderer = _renderers[index];
            partRenderer.sharedMaterial = material;
            partRenderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            partRenderer.enabled = true;
            _used[index] = true;

            // The part sits at the fragment's origin without rotation, so mesh bounds are local bounds.
            Bounds bounds = data.Bounds;
            if (any)
            {
                _localBounds.Encapsulate(bounds);
            }
            else
            {
                _localBounds = bounds;
                any = true;
            }
        }

        private void DestroyMesh(int index)
        {
            if (_meshes[index] == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(_meshes[index]);
            }
            else
            {
                DestroyImmediate(_meshes[index]);
            }

            _meshes[index] = null;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < PartCount; i++)
            {
                DestroyMesh(i);
            }
        }
    }
}
