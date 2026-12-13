using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// One built fragment of the maze: 8 x 8 nodes. Sits on the fragment's root object, whose
    /// origin is the fragment's minimum corner; the Walls and Ground objects are its children.
    /// <para>
    /// The object, its two parts and their meshes are made once and reused: when the world
    /// lets the fragment go it returns to a pool, and the next fragment that loads rewrites
    /// the meshes and moves the object to its own place.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MazeFragment : MonoBehaviour
    {
        private Mesh _crowns;
        private MeshRenderer _crownRenderer;
        private MaterialPropertyBlock _crownSurface;
        private MeshCollider _wallsCollider;
        private MeshCollider _groundCollider;

        /// <summary>Which fragment of the world this is right now.</summary>
        public FragmentKey Key { get; private set; }

        /// <summary>The region the fragment belongs to; null while it waits in the pool.</summary>
        public RegionData Region { get; private set; }

        /// <summary>Fragment coordinates inside the region.</summary>
        public Vector2Int Coordinates => Key.Fragment;

        public RectInt NodeRange { get; private set; }

        public RectInt TileRange { get; private set; }

        /// <summary>Seed for anything random that belongs to this fragment.</summary>
        public int Seed { get; private set; }

        /// <summary>The object that carries the wall mesh, on the Wall layer; inactive when the fragment has no walls.</summary>
        public GameObject Walls { get; private set; }

        /// <summary>The object that carries the ground mesh, on the Ground layer; inactive when the fragment has no floor.</summary>
        public GameObject Ground { get; private set; }

        public MeshRenderer WallsRenderer { get; private set; }

        public MeshRenderer GroundRenderer { get; private set; }

        /// <summary>The object that carries the water surface; inactive where the fragment has no standing water.</summary>
        public GameObject Water { get; private set; }

        public MeshRenderer WaterRenderer { get; private set; }

        public Mesh WaterMesh { get; private set; }

        /// <summary>True when the fragment shows standing water.</summary>
        public bool HasWater { get; private set; }

        public Mesh WallsMesh { get; private set; }

        public Mesh GroundMesh { get; private set; }

        public bool HasWalls { get; private set; }

        public bool HasGround { get; private set; }

        /// <summary>True once the colliders are in place; until then the fragment is only seen.</summary>
        public bool HasColliders { get; private set; }

        public int TriangleCount { get; private set; }

        public int VertexCount { get; private set; }

        /// <summary>Makes an empty, inactive fragment object under a parent.</summary>
        internal static MazeFragment Create(Transform parent, Material wallMaterial, Material groundMaterial)
        {
            var root = new GameObject("Fragment");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            var fragment = root.AddComponent<MazeFragment>();

            fragment.WallsMesh = new Mesh { name = "Walls" };
            fragment.WallsMesh.MarkDynamic();
            fragment.Walls = fragment.CreatePart("Walls", GameLayers.Wall, fragment.WallsMesh, wallMaterial, out MeshRenderer wallsRenderer, out fragment._wallsCollider);
            fragment.WallsRenderer = wallsRenderer;

            var crowns = new GameObject("Crowns") { layer = GameLayers.Wall };
            crowns.transform.SetParent(root.transform, false);
            fragment._crowns = new Mesh { name = "Crowns" };
            fragment._crowns.MarkDynamic();
            crowns.AddComponent<MeshFilter>().sharedMesh = fragment._crowns;
            fragment._crownRenderer = crowns.AddComponent<MeshRenderer>();
            fragment._crownRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fragment._crownSurface = new MaterialPropertyBlock();
            var lod = crowns.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(.39f, new Renderer[] { fragment._crownRenderer }) });
            lod.localReferencePoint = new Vector3(.5f, .2f, .5f) * MazeMetrics.FragmentSize;
            lod.size = MazeMetrics.FragmentSize;

            fragment.GroundMesh = new Mesh { name = "Ground" };
            fragment.GroundMesh.MarkDynamic();
            fragment.Ground = fragment.CreatePart("Ground", GameLayers.Ground, fragment.GroundMesh, groundMaterial, out MeshRenderer groundRenderer, out fragment._groundCollider);
            fragment.GroundRenderer = groundRenderer;

            // The water surface: drawn, never collided with, casts no shadow.
            fragment.WaterMesh = new Mesh { name = "Water" };
            fragment.WaterMesh.MarkDynamic();
            var water = new GameObject("Water") { layer = GameLayers.Ground };
            water.transform.SetParent(root.transform, false);
            water.AddComponent<MeshFilter>().sharedMesh = fragment.WaterMesh;
            fragment.WaterRenderer = water.AddComponent<MeshRenderer>();
            fragment.WaterRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fragment.WaterRenderer.receiveShadows = true;
            fragment.Water = water;
            water.SetActive(false);
            return fragment;
        }

        /// <summary>
        /// Turns the object into a fragment of the world: writes the meshes and shows them at
        /// <paramref name="localPosition"/>. The colliders follow with <see cref="AttachColliders"/>.
        /// </summary>
        internal void Bind(RegionData region, FragmentKey key, Vector3 localPosition, FragmentMeshData data, LandMaterialSet materials = null)
        {
            Key = key;
            Region = region;
            NodeRange = region.GetFragmentNodeRange(key.Fragment.x, key.Fragment.y);
            TileRange = region.GetFragmentTileRange(key.Fragment.x, key.Fragment.y);
            Seed = region.GetFragmentSeed(key.Fragment.x, key.Fragment.y);
            HasColliders = false;

            ApplyPristineBounds(region, key.Fragment);
            HasWalls = data.HasWalls;
            if (HasWalls)
            {
                data.ApplyWalls(WallsMesh);
            }

            HasGround = data.HasGround;
            if (HasGround)
            {
                data.ApplyGround(GroundMesh);
            }

            // The land of the region decides which stone, ground and water the fragment wears.
            Material waterMaterial = null;
            if (materials != null)
            {
                SetMaterial(WallsRenderer, materials.Wall(region.Land));
                SetMaterial(GroundRenderer, materials.Ground(region.Land));
                waterMaterial = materials.Water(region.Land);
                SetMaterial(WaterRenderer, waterMaterial);
            }

            SetActive(_crownRenderer.gameObject, data.CrownTriangleCount > 0);
            if (data.CrownTriangleCount > 0)
            {
                data.ApplyCrowns(_crowns);
                SetMaterial(_crownRenderer, WallsRenderer.sharedMaterial);
                // Reuse the wall's height-blended scan for clumped moss, ash and chalk.
                WallsRenderer.GetPropertyBlock(_crownSurface);
                if (region.Land == LandKind.Popielisko || region.Land == LandKind.BladeMury)
                {
                    _crownSurface.SetFloat("_MossAmount", 1.65f);
                    _crownSurface.SetFloat("_MossSaturation", 0f);
                    _crownSurface.SetColor("_MossColor", region.Land == LandKind.Popielisko
                        ? new Color(.45f, .42f, .39f) : new Color(.79f, .79f, .76f));
                }
                else if (region.Land == LandKind.MistyMarshes || region.Land == LandKind.OvergrownWalls)
                {
                    _crownSurface.SetFloat("_MossAmount", 1.8f);
                }
                _crownRenderer.SetPropertyBlock(_crownSurface);
            }

            HasWater = data.HasWater && waterMaterial != null;
            if (HasWater)
            {
                data.ApplyWater(WaterMesh);
            }

            TriangleCount = data.TriangleCount;
            VertexCount = data.VertexCount;

            SetActive(Walls, HasWalls);
            SetActive(Ground, HasGround);
            SetActive(Water, HasWater);
            transform.localPosition = localPosition;
            gameObject.SetActive(true);
        }

        /// <summary>
        /// Gives the fragment its colliders. Cheap when the meshes were baked beforehand with
        /// <c>Physics.BakeMesh</c>; otherwise the meshes are cooked here.
        /// </summary>
        internal void AttachColliders()
        {
            if (HasWalls)
            {
                _wallsCollider.sharedMesh = WallsMesh;
            }

            if (HasGround)
            {
                _groundCollider.sharedMesh = GroundMesh;
            }

            HasColliders = true;
        }

        /// <summary>Takes the fragment out of the world; it keeps its objects for the next use.</summary>
        internal void Unbind()
        {
            gameObject.SetActive(false);
            _wallsCollider.sharedMesh = null;
            _groundCollider.sharedMesh = null;
            HasColliders = false;
            Region = null;
            TriangleCount = 0;
            VertexCount = 0;
        }

        private GameObject CreatePart(string partName, int layer, Mesh mesh, Material material, out MeshRenderer partRenderer, out MeshCollider partCollider)
        {
            var part = new GameObject(partName) { layer = layer };
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            partRenderer = part.AddComponent<MeshRenderer>();
            partRenderer.sharedMaterial = material;
            partCollider = part.AddComponent<MeshCollider>();
            return part;
        }

        // Fragment-local bounds survive floating-origin shifts. Clear overrides on pool reuse.
        private void ApplyPristineBounds(RegionData region, Vector2Int fragment)
        {
            MaterialPropertyBlock block = null;
            // The wall face can belong to the neighbouring fragment at a seam.
            RectInt padded = new RectInt(NodeRange.min - Vector2Int.one, NodeRange.size + 2 * Vector2Int.one);
            foreach (Chamber room in region.Chambers)
            {
                if (room.Anomaly != AnomalyKind.Untouched || !room.Nodes.Overlaps(padded)) continue;
                Vector3 centre = room.WorldCenter - region.GetFragmentOrigin(fragment.x, fragment.y);
                block = new MaterialPropertyBlock();
                block.SetVector("_PristineRoom", new Vector4(centre.x, centre.z,
                    room.WorldSize.x * 0.5f + 0.02f, room.WorldSize.y * 0.5f + 0.02f));
                break;
            }
            if (block == null && !WallsRenderer.HasPropertyBlock()) return;
            WallsRenderer.SetPropertyBlock(block);
            GroundRenderer.SetPropertyBlock(block);
        }

        private static void SetMaterial(MeshRenderer renderer, Material material)
        {
            if (material != null && renderer.sharedMaterial != material)
            {
                renderer.sharedMaterial = material;
            }
        }

        private static void SetActive(GameObject part, bool active)
        {
            if (part.activeSelf != active)
            {
                part.SetActive(active);
            }
        }

        /// <summary>Destroys the two meshes; the fragment is of no use afterwards.</summary>
        internal void DestroyMeshes()
        {
            _wallsCollider.sharedMesh = null;
            _groundCollider.sharedMesh = null;
            DestroyMesh(WallsMesh);
            DestroyMesh(GroundMesh);
            DestroyMesh(WaterMesh);
            DestroyMesh(_crowns);
            WallsMesh = null;
            GroundMesh = null;
            WaterMesh = null;
            _crowns = null;
        }

        private void OnDestroy()
        {
            DestroyMesh(WallsMesh);
            DestroyMesh(GroundMesh);
            DestroyMesh(WaterMesh);
            DestroyMesh(_crowns);
        }

        private static void DestroyMesh(Mesh mesh)
        {
            if (mesh == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(mesh);
            }
            else
            {
                DestroyImmediate(mesh);
            }
        }
    }
}
