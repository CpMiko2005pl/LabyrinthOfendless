using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Turns the planned dressing of one fragment into GameObjects, one step at a time so the
    /// caller can spread the work over frames: first the fallen wall blocks as one mesh, then
    /// each prop, then the pools. Every solid prop gets a simple collider on the Prop layer and
    /// a carving NavMeshObstacle; a burning fire pit gets its flames, embers, light and sound.
    /// <para>
    /// Nothing built here is destroyed while the world lives. <see cref="Release"/> takes the
    /// dressing of a fragment apart and puts every piece into a pool by kind; the next
    /// fragment that needs such a piece refits one from the pool instead of making it.
    /// </para>
    /// </summary>
    public sealed class PropFragmentBuilder
    {
        public const string PartObjectName = "Props";

        // Pool keys: the models use their kind, the rest follow the generated kinds.
        // Above every PropKind number (lands reserve up to 139), so a prop never shares a pool with these.
        private const int TreeKey = 199;
        /// <summary>First pool key that is not a prop; every <see cref="PropKind"/> stays below it.</summary>
        public const int FirstSpecialKey = TreeKey;
        private const int BlockKey = 200;
        private const int RubbleKey = 201;
        private const int FireKey = 202;
        private const int ColdFireKey = 203;
        private const int WaterKey = 204;
        private const int DripKey = 205;
        private const int BrazierFireKey = 206;
        private const int BrazierColdKey = 207;
        private const int TorchFireKey = 208;
        private const int LampFireKey = 209;
        private const int KeyCount = 210;

        // Logs in an iron basket: the pit's logs at this scale.
        private const float BrazierLogScale = 0.5f;

        // Rubble is merged into meshes of at most this many blocks, a step adds blocks until
        // it has copied about this many vertices, and the upload of a finished mesh is a step
        // of its own.
        public const int RubbleBlocksPerMesh = 24;
        public const int RubbleVerticesPerStep = 3500;

        // The merged rubble shows its detailed level up to this far beyond its middle and its
        // coarse level up to the second distance, metres.
        private const float RubbleDetailReach = 30f;
        private const float RubbleCullReach = 150f;

        // Screen height of an object one metre high at one metre, for the 70 degree view.
        private const float ScreenHeightPerMetre = 1f / 1.4f;

        // The water in a well, in the well's own frame: the bore is 0.45-0.48 m wide at every
        // height, so a disc a little wider runs into the stone all round.
        private const float WellWaterHeight = 0.4f;
        private const float WellWaterRadius = 0.52f;
        private const int WellWaterSegments = 24;

        // Screen heights at which a scanned model drops to its next level of detail.
        private static readonly float[] s_lodHeights = { 0.2f, 0.07f, 0.03f };
        private static readonly string[] s_kindNames = new string[KeyCount];

        private readonly PropSet _set;
        private readonly Transform _poolRoot;
        private readonly RubbleMeshBuilder _rubble;
        private readonly LOD[] _rubbleLods = new LOD[2];
        private readonly DeadTreeMeshBuilder _trees = new DeadTreeMeshBuilder();
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>();
        private readonly List<Renderer> _renderers = new List<Renderer>(16);
        private readonly List<MeshRenderer> _shaded = new List<MeshRenderer>(16);
        private readonly Stack<PropInstance>[] _pools = new Stack<PropInstance>[KeyCount];
        private readonly Stack<PropFragment> _freeParts = new Stack<PropFragment>(16);
        private readonly Material[] _oneMaterial = new Material[1];
        private readonly Mesh[] _flameMeshes = new Mesh[4];
        private Mesh _logMesh;
        private Mesh _wellWaterMesh;

        // The fragment being built.
        private RegionDressing _plan;
        private VegetationField _field;
        private PropFragment _current;
        private Transform _part;
        private Vector3 _origin;
        private IReadOnlyList<int> _props;
        private IReadOnlyList<int> _poolIndices;
        private int _step;
        private int _rubbleCursor;

        /// <param name="wallMaterial">Unused since the rubble has its own material in the prop set; kept for callers.</param>
        /// <param name="poolRoot">
        /// An inactive object that holds the pieces nobody needs at the moment; null makes one
        /// that belongs to no parent.
        /// </param>
        public PropFragmentBuilder(PropSet set, Material wallMaterial, Transform poolRoot = null)
        {
            _set = set;
            _rubble = new RubbleMeshBuilder(set != null ? set.RubblePieces : null);
            if (poolRoot == null)
            {
                var pool = new GameObject("Prop Pool");
                pool.SetActive(false);
                poolRoot = pool.transform;
                OwnsPoolRoot = true;
            }

            _poolRoot = poolRoot;
            for (int i = 0; i < KeyCount; i++)
            {
                _pools[i] = new Stack<PropInstance>();
            }
        }

        /// <summary>Everything burning that stands in the world right now: fire pits, braziers, torches and lamps.</summary>
        public List<PropFire> Fires { get; } = new List<PropFire>();

        /// <summary>Hosts of the dripping water sound, one per pool that exists right now.</summary>
        public List<GameObject> WaterSounds { get; } = new List<GameObject>();

        /// <summary>The object pooled pieces wait under.</summary>
        public Transform PoolRoot => _poolRoot;

        /// <summary>True when the builder made its own pool object and destroys it in <see cref="DestroyOwnedMeshes"/>.</summary>
        public bool OwnsPoolRoot { get; }

        /// <summary>Props that stand in the world right now.</summary>
        public int PropCount { get; private set; }

        public int ColliderCount { get; private set; }

        public int ObstacleCount => ColliderCount;

        public int RendererCount { get; private set; }

        /// <summary>Triangles of everything that stands right now, each scanned model at its finest level.</summary>
        public long Triangles { get; private set; }

        public int PoolCount { get; private set; }

        /// <summary>Pieces in use in built fragments.</summary>
        public int ActiveCount { get; private set; }

        /// <summary>Pieces waiting in the pools.</summary>
        public int PooledCount { get; private set; }

        /// <summary>Pieces ever made; stays flat once the pools have filled.</summary>
        public int CreatedCount { get; private set; }

        /// <summary>Props objects (one per dressed fragment) ever made.</summary>
        public int CreatedPartCount { get; private set; }

        /// <summary>Props objects waiting for a fragment.</summary>
        public int PooledPartCount => _freeParts.Count;

        public bool IsBuilding => _current != null;

        /// <summary>What the last <see cref="Step"/> built: "Rubble", "Water", "Fire" or the kind of a prop; with " (new)" when it was not taken from a pool.</summary>
        public string LastStep { get; private set; } = string.Empty;

        /// <summary>The fragment being built, or null.</summary>
        public PropFragment Current => _current;

        /// <summary>Meshes shared by all fires; the owner destroys them with the world.</summary>
        public IReadOnlyList<Mesh> OwnedMeshes => _ownedMeshes;

        /// <summary>
        /// Starts a fragment. <paramref name="root"/> is the fragment's object; the dressing
        /// and the field are those of the fragment's region.
        /// </summary>
        public PropFragment Begin(RegionDressing plan, VegetationField field, Vector2Int coordinates, Transform root)
        {
            _plan = plan;
            _field = field;
            _origin = plan.Region.GetFragmentOrigin(coordinates.x, coordinates.y);
            _props = plan.GetFragmentProps(coordinates.x, coordinates.y);
            _poolIndices = plan.GetFragmentPools(coordinates.x, coordinates.y);
            _step = -1;
            _rubbleCursor = 0;
            _rubble.Clear();
            _rubble.Field = field;

            PropFragment part;
            if (_freeParts.Count > 0)
            {
                part = _freeParts.Pop();
            }
            else
            {
                part = new GameObject(PartObjectName).AddComponent<PropFragment>();
                CreatedPartCount++;
            }

            part.transform.SetParent(root, false);
            part.Coordinates = coordinates;
            part.ResetCounts();
            _current = part;
            _part = part.transform;
            return part;
        }

        /// <summary>Builds the next piece of the fragment; false once the fragment is done.</summary>
        public bool Step()
        {
            if (_current == null)
            {
                return false;
            }

            if (_step < 0)
            {
                LastStep = "Rubble";
                if (BuildRubble())
                {
                    _step = 0;
                }

                return true;
            }

            while (_step < _props.Count)
            {
                PropPlacement prop = _plan.Props[_props[_step++]];
                if (PropCatalog.IsRubble(prop.Kind))
                {
                    continue;
                }

                BuildProp(prop);
                return true;
            }

            int pool = _step - _props.Count;
            if (pool < _poolIndices.Count)
            {
                LastStep = "Water";
                BuildPool(_plan.Pools[_poolIndices[pool]]);
                _step++;
                return true;
            }

            Finish();
            return false;
        }

        /// <summary>Builds a whole fragment at once.</summary>
        public PropFragment BuildAll(RegionDressing plan, VegetationField field, Vector2Int coordinates, Transform root)
        {
            PropFragment part = Begin(plan, field, coordinates, root);
            while (Step())
            {
            }

            return part;
        }

        /// <summary>
        /// Makes one piece of every kind and puts it into the pools, so that the first time a
        /// kind is needed in the game costs no more than any other time. Call it while the
        /// world is still loading; it takes some tens of milliseconds.
        /// </summary>
        public void Prewarm(RegionDressing plan, VegetationField field)
        {
            if (_current != null || plan == null || field == null)
            {
                return;
            }

            PropFragment part = Begin(plan, field, Vector2Int.zero, _poolRoot);
            foreach (PropKind kind in (PropKind[])System.Enum.GetValues(typeof(PropKind)))
            {
                if (PropCatalog.IsRubble(kind))
                {
                    continue;
                }

                bool tree = kind == PropKind.DeadTree;
                Vector3 scale = tree ? new Vector3(6f, 6f, 6f) : Vector3.one;
                bool solid = tree || PropCatalog.Get(kind).Solid;
                bool burns = PropCatalog.TryGetFlameSocket(kind, out Vector3 _);
                BuildProp(new PropPlacement(kind, 0, _origin, Quaternion.identity, scale, Vector3.one, default, solid, burns, 1u));
                if (kind == PropKind.FirePit || kind == PropKind.Brazier)
                {
                    // The cold fuel too.
                    BuildFire(new PropPlacement(kind, 0, _origin, Quaternion.identity, scale, Vector3.one, default, solid, false, 1u));
                }
            }

            Finish();
            Release(part);
        }

        /// <summary>Gives up the fragment being built and returns what was made of it to the pools.</summary>
        public void Cancel()
        {
            if (_current != null)
            {
                PropFragment part = _current;
                Finish();
                Release(part);
            }
        }

        /// <summary>
        /// Takes the dressing of a fragment apart: every piece and the Props object itself go
        /// back to the pools. Nothing is left under the fragment's root.
        /// </summary>
        public void Release(PropFragment part)
        {
            if (part == null)
            {
                return;
            }

            if (part == _current)
            {
                Finish();
            }

            List<PropInstance> instances = part.Instances;
            for (int i = 0; i < instances.Count; i++)
            {
                PropInstance instance = instances[i];
                if (instance == null)
                {
                    continue;
                }

                if (instance.Fire != null)
                {
                    Fires.Remove(instance.Fire);
                    instance.Fire.Rebind(0);
                }
                else if (instance.PoolKey == DripKey)
                {
                    WaterSounds.Remove(instance.gameObject);
                }

                instance.transform.SetParent(_poolRoot, false);
                _pools[instance.PoolKey].Push(instance);
            }

            ActiveCount -= instances.Count;
            PooledCount += instances.Count;
            instances.Clear();

            PropCount -= part.PropCount;
            PoolCount -= part.PoolCount;
            ColliderCount -= part.ColliderCount;
            RendererCount -= part.RendererCount;
            Triangles -= part.Triangles;
            part.ResetCounts();

            part.transform.SetParent(_poolRoot, false);
            _freeParts.Push(part);
        }

        /// <summary>Destroys the meshes shared by all fires and, if the builder made it, the pool object with everything in it.</summary>
        public void DestroyOwnedMeshes()
        {
            foreach (Mesh mesh in _ownedMeshes)
            {
                DestroyObject(mesh);
            }

            _ownedMeshes.Clear();

            // Meshes of pooled pieces; in the Editor outside Play Mode nobody else lets them go.
            for (int key = 0; key < _pools.Length; key++)
            {
                foreach (PropInstance instance in _pools[key])
                {
                    if (instance != null && instance.OwnedMesh != null)
                    {
                        DestroyObject(instance.OwnedMesh);
                        instance.OwnedMesh = null;
                    }

                    if (instance != null && instance.OwnedLowMesh != null)
                    {
                        DestroyObject(instance.OwnedLowMesh);
                        instance.OwnedLowMesh = null;
                    }
                }
            }

            if (OwnsPoolRoot && _poolRoot != null)
            {
                DestroyObject(_poolRoot.gameObject);
            }
        }

        private static void DestroyObject(Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(target);
            }
            else
            {
                Object.DestroyImmediate(target);
            }
        }

        private void Finish()
        {
            _current = null;
            _part = null;
            _plan = null;
            _field = null;
            _props = null;
            _poolIndices = null;
        }

        // Takes a piece from its pool or makes a new, empty one; either way it now stands on
        // the fragment being built.
        private PropInstance Acquire(int key, string name, Vector3 localPosition, Quaternion localRotation, out bool created)
        {
            Stack<PropInstance> pool = _pools[key];
            PropInstance instance;
            if (pool.Count > 0)
            {
                instance = pool.Pop();
                PooledCount--;
                created = false;
            }
            else
            {
                instance = new GameObject(name) { layer = GameLayers.Prop }.AddComponent<PropInstance>();
                instance.PoolKey = key;
                CreatedCount++;
                created = true;
            }

            Transform transform = instance.transform;
            transform.SetParent(_part, false);
            transform.SetLocalPositionAndRotation(localPosition, localRotation);
            _current.Instances.Add(instance);
            ActiveCount++;
            return instance;
        }

        // Adds what a piece that is now in use contributes to the counts.
        private void Count(PropInstance instance)
        {
            _current.ColliderCount += instance.ColliderCount;
            _current.RendererCount += instance.RendererCount;
            _current.Triangles += instance.Triangles;
            ColliderCount += instance.ColliderCount;
            RendererCount += instance.RendererCount;
            Triangles += instance.Triangles;
        }

        private void CountProp()
        {
            PropCount++;
            _current.PropCount++;
        }

        // ---- Rubble ----

        // The fallen masonry of the fragment, merged into meshes of a few dozen blocks. A step
        // copies the pieces of some blocks (and gives the solid ones their colliders); when a
        // mesh is full, or the fragment has no more blocks, the next step uploads it. Returns
        // true once all the rubble of the fragment stands.
        private bool BuildRubble()
        {
            SkipToRubble();
            bool more = _rubbleCursor < _props.Count;
            if (_rubble.BlockCount > 0 && (!more || _rubble.BlockCount >= RubbleBlocksPerMesh))
            {
                LastStep = "Rubble upload";
                FlushRubble();
                return !more;
            }

            if (!more)
            {
                return true;
            }

            LastStep = "Rubble";
            int vertices = 0;
            while (more && vertices < RubbleVerticesPerStep && _rubble.BlockCount < RubbleBlocksPerMesh)
            {
                PropPlacement block = _plan.Props[_props[_rubbleCursor++]];
                vertices += _rubble.Add(block, _origin);
                CountProp();
                if (block.Solid)
                {
                    PropInstance piece = Acquire(BlockKey, "Block", block.Position - _origin, block.Rotation, out bool created);
                    if (created)
                    {
                        AddBox(piece, Vector3.zero, Vector3.one);
                    }

                    var size = new Vector3(block.Size.x * 0.92f, block.Size.y * 0.92f, block.Size.z * 0.92f);
                    piece.Box.size = size;
                    piece.Obstacle.size = size;
                    Count(piece);
                }

                SkipToRubble();
                more = _rubbleCursor < _props.Count;
            }

            return false;
        }

        private void SkipToRubble()
        {
            while (_rubbleCursor < _props.Count && !PropCatalog.IsRubble(_plan.Props[_props[_rubbleCursor]].Kind))
            {
                _rubbleCursor++;
            }
        }

        private void FlushRubble()
        {
            PropInstance rubble = Acquire(RubbleKey, "Rubble", Vector3.zero, Quaternion.identity, out bool created);
            if (created)
            {
                rubble.OwnedMesh = new Mesh { name = "Rubble" };
                rubble.OwnedLowMesh = new Mesh { name = "Rubble LOD1" };
                GameObject near = NewChild("Rubble LOD0", rubble.transform, Vector3.zero, Quaternion.identity);
                GameObject far = NewChild("Rubble LOD1", rubble.transform, Vector3.zero, Quaternion.identity);
                MeshRenderer detailed = AddRenderer(rubble, near, rubble.OwnedMesh, _set.RubbleMaterial, ShadowCastingMode.On);
                MeshRenderer coarse = AddRenderer(rubble, far, rubble.OwnedLowMesh, _set.RubbleMaterial, ShadowCastingMode.On);
                rubble.Renderers = new[] { detailed, coarse };
                rubble.RendererCount = 1; // one level shows at a time
                LODGroup group = rubble.gameObject.AddComponent<LODGroup>();
                group.fadeMode = LODFadeMode.None;
                rubble.Lods = group;
            }

            _rubble.ApplyTo(rubble.OwnedMesh, rubble.OwnedLowMesh, out Bounds bounds);

            // The group's size is that of the merged blocks, so each level reaches a fixed
            // distance beyond their middle whatever the size of the heap.
            float size = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z), 1f);
            float half = size * 0.5f;
            _rubbleLods[0] = new LOD(size * ScreenHeightPerMetre / (half + RubbleDetailReach), RendererArray(rubble.Renderers, 0));
            _rubbleLods[1] = new LOD(size * ScreenHeightPerMetre / (half + RubbleCullReach), RendererArray(rubble.Renderers, 1));
            rubble.Lods.localReferencePoint = bounds.center;
            rubble.Lods.size = size;
            rubble.Lods.SetLODs(_rubbleLods);

            rubble.Triangles = _rubble.TriangleCount;
            Count(rubble);
            _rubble.Clear();
        }

        // One-renderer arrays for the LOD levels of the rubble, made once per pooled piece.
        private readonly Dictionary<MeshRenderer, Renderer[]> _singleRenderers = new Dictionary<MeshRenderer, Renderer[]>();

        private Renderer[] RendererArray(MeshRenderer[] renderers, int index)
        {
            MeshRenderer renderer = renderers[index];
            if (!_singleRenderers.TryGetValue(renderer, out Renderer[] array))
            {
                array = new Renderer[] { renderer };
                _singleRenderers.Add(renderer, array);
            }

            return array;
        }

        // ---- Props ----

        private void BuildProp(in PropPlacement prop)
        {
            CountProp();
            if (prop.Kind == PropKind.DeadTree)
            {
                BuildTree(prop);
                return;
            }

            BuildModelInstance(prop);
            // The hunter gate already has a pair of drapes inside. Mirror each on the
            // approach as part of the same visual, leaving both dressing plans intact.
            if (prop.Kind != PropKind.HunterDrape || _plan == null) return;
            RegionData region = _plan.Region;
            for (int i = 0; i < MazeDirections.Count; i++)
            {
                var side = (MazeDirection)i;
                Vector3 outward = MazeDirections.ToVector3(side);
                Vector3 gate = region.GetNodeCenter(region.GetGateNode(side));
                Vector3 delta = prop.Position - gate;
                if (Vector3.Dot(prop.Rotation * Vector3.forward, outward) > -.99f) continue;
                delta.y = 0f;
                if (delta.sqrMagnitude > 9f || LandMap.Of(region.WorldSeed,
                    MazeDirections.Step(region.Coordinates, side)) == LandKind.HunterQuarter) continue;
                float distance = MazeMetrics.NodePitch * .5f - Vector3.Dot(delta, outward);
                Vector3 position = prop.Position + outward * (2f * distance);
                BuildModelInstance(new PropPlacement(prop.Kind, -1, position, Quaternion.LookRotation(outward),
                    prop.Scale, prop.Size, default, false, false, prop.Seed));
                break;
            }
        }

        private void BuildModelInstance(in PropPlacement prop)
        {
            PropModel model = _set.GetModel(prop.Kind);
            if (model == null || !model.IsValid)
            {
                return;
            }

            PropInstance root = Acquire((int)prop.Kind, KindName(prop.Kind), prop.Position - _origin, prop.Rotation, out bool created);
            root.transform.localScale = prop.Scale;
            LastStep = created ? root.name + " (new)" : root.name;
            if (created)
            {
                BuildModel(root, prop.Kind, model);
            }

            // A burning torch or lamp glows in its head or its glass.
            uint shading = PropShading.Pack(_field.GroundOpenness(prop.Position.x, prop.Position.z), prop.Seed, prop.Lit);
            MeshRenderer[] renderers = root.Renderers;
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].SetShaderUserValue(shading);
            }

            Count(root);
            if (prop.Kind == PropKind.FirePit || prop.Kind == PropKind.Brazier || (prop.Lit && PropCatalog.TryGetFlameSocket(prop.Kind, out Vector3 _)))
            {
                BuildFire(prop);
            }
        }

        // The parts of a scanned model: made once per pooled piece, the same wherever it stands.
        private void BuildModel(PropInstance root, PropKind kind, PropModel model)
        {
            PropCatalog.Entry entry = PropCatalog.Get(kind);

            // One renderer per part and level; the LOD group shows one level at a time.
            int levels = 0;
            foreach (PropPart part in model.Parts)
            {
                levels = Mathf.Max(levels, part.Lods.Length);
            }

            // A part with fewer levels than the model keeps showing its coarsest one.
            var lods = new LOD[levels];
            var coarsest = new Renderer[model.Parts.Length];
            _shaded.Clear();
            for (int level = 0; level < levels; level++)
            {
                _renderers.Clear();
                for (int p = 0; p < model.Parts.Length; p++)
                {
                    PropPart part = model.Parts[p];
                    if (level >= part.Lods.Length)
                    {
                        _renderers.Add(coarsest[p]);
                        continue;
                    }

                    Mesh mesh = part.Lods[level];
                    GameObject child = NewChild(mesh.name, root.transform, part.Position, part.Rotation);
                    child.transform.localScale = part.Scale;
                    bool shadows = entry.CastsShadows && level < 2;
                    MeshRenderer renderer = AddRenderer(root, child, mesh, part.Materials, shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
                    _renderers.Add(renderer);
                    _shaded.Add(renderer);
                    coarsest[p] = renderer;
                    if (level == 0)
                    {
                        root.Triangles += TriangleCount(mesh);
                    }
                }

                float height = level == levels - 1 ? entry.CullScreenSize : Mathf.Max(s_lodHeights[Mathf.Min(level, s_lodHeights.Length - 1)], entry.CullScreenSize * 1.5f);
                lods[level] = new LOD(height, _renderers.ToArray());
            }

            root.Renderers = _shaded.ToArray();
            LODGroup group = root.gameObject.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.None;
            group.SetLODs(lods);
            group.RecalculateBounds();
            root.Lods = group;

            // Only the kinds that are planned as solid get a collider; the plan is the same for
            // every prop of a kind.
            if (PropCatalog.Get(kind).Solid)
            {
                AddSolid(root, kind, model.Bounds, entry.ColliderShrink);
            }

            if (kind == PropKind.Well && _set.WellWaterMaterial != null)
            {
                GameObject water = NewChild("Well Water", root.transform, new Vector3(0f, WellWaterHeight, 0f), Quaternion.identity);
                AddRenderer(root, water, WellWaterMesh(), _set.WellWaterMaterial, ShadowCastingMode.Off);
                root.Triangles += WellWaterSegments;
            }
        }

        // A flat disc; the water shader reads sky openness from the red of its vertex colour.
        private Mesh WellWaterMesh()
        {
            if (_wellWaterMesh != null)
            {
                return _wellWaterMesh;
            }

            var vertices = new Vector3[WellWaterSegments + 1];
            var normals = new Vector3[vertices.Length];
            var colours = new Color32[vertices.Length];
            var indices = new int[WellWaterSegments * 3];
            for (int i = 0; i < vertices.Length; i++)
            {
                if (i > 0)
                {
                    float angle = (i - 1) * Mathf.PI * 2f / WellWaterSegments;
                    vertices[i] = new Vector3(Mathf.Cos(angle) * WellWaterRadius, 0f, Mathf.Sin(angle) * WellWaterRadius);
                }

                normals[i] = Vector3.up;

                // Down in the bore the curb hides most of the sky.
                colours[i] = new Color32(70, 0, 0, 255);
            }

            for (int i = 0; i < WellWaterSegments; i++)
            {
                // Clockwise seen from above, so the face looks up.
                indices[i * 3] = 0;
                indices[i * 3 + 1] = 1 + (i + 1) % WellWaterSegments;
                indices[i * 3 + 2] = 1 + i;
            }

            _wellWaterMesh = new Mesh { name = "Well Water" };
            _wellWaterMesh.SetVertices(vertices);
            _wellWaterMesh.SetNormals(normals);
            _wellWaterMesh.SetColors(colours);
            _wellWaterMesh.SetTriangles(indices, 0);
            _wellWaterMesh.RecalculateBounds();
            _ownedMeshes.Add(_wellWaterMesh);
            return _wellWaterMesh;
        }

        private static void AddSolid(PropInstance root, PropKind kind, Bounds bounds, Vector2 shrink)
        {
            Vector3 size = bounds.size;
            float height = size.y * shrink.y;
            switch (kind)
            {
                case PropKind.DeadTrunk:
                case PropKind.Bucket:
                    AddCapsule(root, new Vector3(0f, height * 0.5f, 0f), Mathf.Max(size.x, size.z) * 0.5f * shrink.x, height, 1);
                    break;
                case PropKind.FallenTrunk:
                {
                    // Lies along its long axis.
                    bool alongX = size.x >= size.z;
                    float radius = Mathf.Min(height, alongX ? size.z : size.x) * 0.5f;
                    AddCapsule(root, new Vector3(bounds.center.x, radius, bounds.center.z), radius, (alongX ? size.x : size.z) * shrink.x, alongX ? 0 : 2);
                    break;
                }

                case PropKind.DeadOak:
                case PropKind.DeadOakSmall:
                case PropKind.DeadAsh:
                case PropKind.DeadAshTall:
                    // Round the trunk only: the crown hangs over the corridor above head height.
                    AddCapsule(root, new Vector3(0f, PropCatalog.TrunkHeight * 0.5f, 0f), PropCatalog.TrunkRadius(kind), PropCatalog.TrunkHeight, 1);
                    break;
                default:
                    AddBox(root, new Vector3(bounds.center.x, height * 0.5f, bounds.center.z), new Vector3(size.x * shrink.x, height, size.z * shrink.x));
                    break;
            }
        }

        private void BuildTree(in PropPlacement prop)
        {
            DeadTreeMeshBuilder.ReadShape(prop.Scale, out float height, out float squeeze, out float lean);
            PropInstance tree = Acquire(TreeKey, "Dead Tree", prop.Position - _origin, prop.Rotation, out bool created);
            LastStep = created ? "Dead Tree (new)" : "Dead Tree";
            if (created)
            {
                tree.OwnedMesh = new Mesh { name = "Dead Tree" };
                MeshRenderer made = AddRenderer(tree, tree.gameObject, tree.OwnedMesh, _set.BarkMaterial, ShadowCastingMode.On);
                tree.Renderers = new[] { made };
                LODGroup group = tree.gameObject.AddComponent<LODGroup>();
                group.fadeMode = LODFadeMode.None;
                group.SetLODs(new[] { new LOD(0.004f, new Renderer[] { made }) });
                tree.Lods = group;
                AddCapsule(tree, Vector3.zero, 0.1f, 1f, 1);
            }

            _trees.BuildInto(tree.OwnedMesh, prop.Seed, height, squeeze, lean);
            tree.Renderers[0].SetShaderUserValue(PropShading.Pack(_field.GroundOpenness(prop.Position.x, prop.Position.z), prop.Seed));
            tree.Triangles = _trees.TriangleCount;
            tree.Lods.RecalculateBounds();

            float radius = DeadTreeMeshBuilder.TrunkRadius(height) * 1.2f;
            float capsuleHeight = Mathf.Max(height * 0.5f, radius * 2f);
            // A leaning trunk stands a little off its foot at the capsule's middle.
            var centre = new Vector3(lean * height * 0.25f, height * 0.25f, 0f);
            tree.Capsule.center = centre;
            tree.Capsule.radius = radius;
            tree.Capsule.height = capsuleHeight;
            tree.Obstacle.center = centre;
            tree.Obstacle.radius = radius;
            tree.Obstacle.height = capsuleHeight;
            Count(tree);
        }

        // ---- Fire ----

        private static FireStyle StyleOf(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.HunterWatch:
                case PropKind.AshCultBrazier:
                case PropKind.Brazier: return FireStyle.Brazier;
                case PropKind.WallTorch: return FireStyle.Torch;
                case PropKind.OilLamp:
                case PropKind.Lantern: return FireStyle.Lamp;
                default: return FireStyle.Pit;
            }
        }

        private Mesh FlameMesh(FireStyle style)
        {
            int index = (int)style;
            if (_flameMeshes[index] == null)
            {
                _flameMeshes[index] = FireMeshes.BuildFlames(style);
                _ownedMeshes.Add(_flameMeshes[index]);
            }

            return _flameMeshes[index];
        }

        // The fire of a prop: burnt logs in a pit or a basket (cold or burning), the flame of a
        // torch or a lamp. It is a piece of its own beside the prop, at the prop's flame socket;
        // the fire is not scaled with the prop.
        private void BuildFire(in PropPlacement prop)
        {
            if (_logMesh == null)
            {
                _logMesh = FireMeshes.BuildLogs();
                _ownedMeshes.Add(_logMesh);
            }

            FireStyle style = StyleOf(prop.Kind);
            bool logs = style == FireStyle.Pit || style == FireStyle.Brazier;
            int key;
            string name;
            switch (style)
            {
                case FireStyle.Brazier:
                    key = prop.Lit ? BrazierFireKey : BrazierColdKey;
                    name = prop.Lit ? "Brazier Fire" : "Brazier Coals";
                    break;
                case FireStyle.Torch:
                    key = TorchFireKey;
                    name = "Torch Flame";
                    break;
                case FireStyle.Lamp:
                    key = LampFireKey;
                    name = "Lamp Flame";
                    break;
                default:
                    key = prop.Lit ? FireKey : ColdFireKey;
                    name = prop.Lit ? "Fire" : "Cold Fire";
                    break;
            }

            PropCatalog.TryGetFlameSocket(prop.Kind, out Vector3 socket);
            Vector3 local = prop.Position - _origin + prop.Rotation * Vector3.Scale(socket, prop.Scale);
            PropInstance fire = Acquire(key, name, local, prop.Rotation, out bool created);
            if (created)
            {
                fire.gameObject.layer = 0;
                if (logs)
                {
                    GameObject host = fire.gameObject;
                    if (style == FireStyle.Brazier)
                    {
                        host = NewChild("Coals", fire.transform, Vector3.zero, Quaternion.identity);
                        host.transform.localScale = Vector3.one * BrazierLogScale;
                    }

                    MeshRenderer logRenderer = AddRenderer(fire, host, _logMesh, _set.CharredMaterial, ShadowCastingMode.On);
                    fire.Renderers = new[] { logRenderer };
                    fire.Triangles = TriangleCount(_logMesh);
                }
                else
                {
                    fire.Renderers = System.Array.Empty<MeshRenderer>();
                }

                if (prop.Lit)
                {
                    BuildFlames(fire, style, prop.Seed);
                }
            }

            // The logs glow where they burn.
            uint shading = PropShading.Pack(_field.GroundOpenness(prop.Position.x, prop.Position.z), prop.Seed >> 3, prop.Lit);
            for (int i = 0; i < fire.Renderers.Length; i++)
            {
                fire.Renderers[i].SetShaderUserValue(shading);
            }

            Count(fire);
            if (!prop.Lit)
            {
                return;
            }

            // The embers drift in the space of the fragment, so they move with the world when
            // its origin shifts.
            if (fire.Embers != null)
            {
                ParticleSystem.MainModule main = fire.Embers.main;
                main.customSimulationSpace = _part;
            }

            fire.Fire.Rebind(prop.Seed);
            Fires.Add(fire.Fire);
        }

        private void BuildFlames(PropInstance fire, FireStyle style, uint seed)
        {
            FireProfile profile = FireProfile.Get(style);
            GameObject flames = NewChild("Flames", fire.transform, Vector3.zero, Quaternion.identity);
            flames.layer = 0;
            MeshRenderer flameRenderer = AddRenderer(fire, flames, FlameMesh(style), _set.FlameMaterial, ShadowCastingMode.Off);
            flameRenderer.receiveShadows = false;
            flameRenderer.lightProbeUsage = LightProbeUsage.Off;

            GameObject lightObject = NewChild("Light", fire.transform, profile.LightOffset, Quaternion.identity);
            lightObject.layer = 0;
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = style == FireStyle.Lamp ? PropFire.LampColor : PropFire.LightColor;
            light.intensity = profile.Intensity;
            light.range = profile.Range;
            light.shadows = LightShadows.None;
            light.shadowNearPlane = style == FireStyle.Pit ? 0.2f : 0.1f;
            light.shadowStrength = 0.85f;
            light.renderMode = LightRenderMode.ForcePixel;

            ParticleSystem embers = null;
            if (profile.HasEmbers)
            {
                embers = BuildEmbers(fire.transform, seed, profile);
                fire.RendererCount++;
                fire.Embers = embers;
            }

            GameObject sound = null;
            AudioClip clip = null;
            if (profile.HasSound)
            {
                sound = NewChild("Crackle", fire.transform, new Vector3(0f, 0.4f * profile.LightOffset.y / 0.7f, 0f), Quaternion.identity);
                sound.layer = 0;
                AudioClip[] loops = _set.FireLoops;
                clip = loops != null && loops.Length > 0 ? loops[(int)(seed % (uint)loops.Length)] : null;
            }

            PropFire component = fire.gameObject.AddComponent<PropFire>();
            component.Initialize(style, light, embers, flameRenderer, sound, clip, seed);
            fire.Fire = component;
        }

        private ParticleSystem BuildEmbers(Transform fire, uint seed, in FireProfile profile)
        {
            // A torch sheds a few sparks from its head, a brazier fewer than a camp fire.
            float size = Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(0.035f, 0.22f, profile.EmberRadius));
            GameObject host = NewChild("Embers", fire, new Vector3(0f, 0.15f * size, 0f), Quaternion.Euler(-90f, 0f, 0f));
            host.layer = 0;
            ParticleSystem system = host.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false;
            system.randomSeed = seed;

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f * size, 2.6f * size);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f * size, 1.3f * size);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f * size, 0.03f * size);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.18f), new Color(1f, 0.32f, 0.08f));
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.Custom;
            main.maxParticles = Mathf.CeilToInt(48f * profile.EmbersPerSecond / 14f);
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = profile.EmbersPerSecond;
            short burst = (short)Mathf.Max(1, Mathf.RoundToInt(profile.EmbersPerSecond * 0.3f));
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, burst, (short)(burst * 2), 4, 1.3f) });

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = profile.EmberRadius;

            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.9f;
            noise.scrollSpeed = 0.6f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.45f, 0.25f), 0.6f), new GradientColorKey(new Color(0.6f, 0.15f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            ParticleSystemRenderer renderer = host.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _set.EmberMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return system;
        }

        // ---- Water ----

        private void BuildPool(WaterPool pool)
        {
            PoolCount++;
            _current.PoolCount++;
            PropInstance water = Acquire(WaterKey, "Water", Vector3.zero, Quaternion.identity, out bool created);
            if (created)
            {
                water.gameObject.layer = 0;
                water.OwnedMesh = new Mesh { name = "Water" };
                MeshRenderer renderer = AddRenderer(water, water.gameObject, water.OwnedMesh, _set.WaterMaterial, ShadowCastingMode.Off);
                renderer.lightProbeUsage = LightProbeUsage.Off;
            }

            WaterMeshBuilder.Build(pool, _field, _origin, water.OwnedMesh);
            water.Triangles = TriangleCount(water.OwnedMesh);
            Count(water);

            Vector2 centre = pool.Center;
            PropInstance sound = Acquire(DripKey, "Drip", new Vector3(centre.x, WaterPool.SurfaceHeight + 0.3f, centre.y) - _origin, Quaternion.identity, out bool createdSound);
            if (createdSound)
            {
                sound.gameObject.layer = 0;
            }

            sound.gameObject.SetActive(false);
            WaterSounds.Add(sound.gameObject);
        }

        // ---- Helpers ----

        private static string KindName(PropKind kind)
        {
            int index = (int)kind;
            if (s_kindNames[index] == null)
            {
                s_kindNames[index] = kind.ToString();
            }

            return s_kindNames[index];
        }

        private static GameObject NewChild(string name, Transform parent, Vector3 localPosition, Quaternion localRotation)
        {
            var go = new GameObject(name) { layer = GameLayers.Prop };
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPosition, localRotation);
            return go;
        }

        private MeshRenderer AddRenderer(PropInstance owner, GameObject go, Mesh mesh, Material material, ShadowCastingMode shadows)
        {
            _oneMaterial[0] = material;
            return AddRenderer(owner, go, mesh, _oneMaterial, shadows);
        }

        private static MeshRenderer AddRenderer(PropInstance owner, GameObject go, Mesh mesh, Material[] materials, ShadowCastingMode shadows)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = shadows;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.allowOcclusionWhenDynamic = true;
            owner.RendererCount++;
            return renderer;
        }

        private static void AddBox(PropInstance owner, Vector3 centre, Vector3 size)
        {
            BoxCollider box = owner.gameObject.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
            owner.Box = box;
            owner.ColliderCount++;

            NavMeshObstacle obstacle = owner.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = centre;
            obstacle.size = size;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            owner.Obstacle = obstacle;
        }

        private static void AddCapsule(PropInstance owner, Vector3 centre, float radius, float height, int direction)
        {
            CapsuleCollider capsule = owner.gameObject.AddComponent<CapsuleCollider>();
            capsule.center = centre;
            capsule.radius = radius;
            capsule.height = Mathf.Max(height, radius * 2f);
            capsule.direction = direction;
            owner.Capsule = capsule;
            owner.ColliderCount++;

            // The obstacle's capsule always stands upright, so a lying one becomes a box.
            NavMeshObstacle obstacle = owner.gameObject.AddComponent<NavMeshObstacle>();
            if (direction == 1)
            {
                obstacle.shape = NavMeshObstacleShape.Capsule;
                obstacle.center = centre;
                obstacle.radius = radius;
                obstacle.height = capsule.height;
            }
            else
            {
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.center = centre;
                float length = capsule.height;
                obstacle.size = direction == 0 ? new Vector3(length, radius * 2f, radius * 2f) : new Vector3(radius * 2f, radius * 2f, length);
            }

            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            owner.Obstacle = obstacle;
        }

        private static long TriangleCount(Mesh mesh)
        {
            long count = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                count += mesh.GetIndexCount(i) / 3;
            }

            return count;
        }
    }
}
