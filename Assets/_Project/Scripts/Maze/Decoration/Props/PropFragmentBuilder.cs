using System.Collections.Generic;
using LabyrinthOfEndless.Core;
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
    /// </summary>
    public sealed class PropFragmentBuilder
    {
        public const string PartObjectName = "Props";

        // Screen heights at which a scanned model drops to its next level of detail.
        private static readonly float[] s_lodHeights = { 0.2f, 0.07f, 0.03f };

        private readonly RegionDressing _plan;
        private readonly PropSet _set;
        private readonly VegetationField _field;
        private readonly Material _wallMaterial;
        private readonly RubbleMeshBuilder _rubble;
        private readonly DeadTreeMeshBuilder _trees = new DeadTreeMeshBuilder();
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>();
        private readonly List<Renderer> _renderers = new List<Renderer>(16);
        private Mesh _flameMesh;
        private Mesh _logMesh;

        // The fragment being built.
        private Transform _part;
        private Vector3 _origin;
        private IReadOnlyList<int> _props;
        private IReadOnlyList<int> _pools;
        private int _step;

        public PropFragmentBuilder(RegionDressing plan, PropSet set, VegetationField field, Material wallMaterial)
        {
            _plan = plan;
            _set = set;
            _field = field;
            _wallMaterial = wallMaterial;
            _rubble = new RubbleMeshBuilder(field);
        }

        /// <summary>Burning fires built so far.</summary>
        public List<PropFire> Fires { get; } = new List<PropFire>();

        /// <summary>Hosts of the dripping water sound, one per pool.</summary>
        public List<GameObject> WaterSounds { get; } = new List<GameObject>();

        public int PropCount { get; private set; }

        public int ColliderCount { get; private set; }

        public int ObstacleCount { get; private set; }

        public int RendererCount { get; private set; }

        /// <summary>Triangles of everything built, each scanned model at its finest level.</summary>
        public long Triangles { get; private set; }

        public int PoolCount { get; private set; }

        public bool IsBuilding => _part != null;

        /// <summary>Meshes made at run time; the owner destroys them with the world.</summary>
        public IReadOnlyList<Mesh> OwnedMeshes => _ownedMeshes;

        /// <summary>Starts a fragment. <paramref name="root"/> is the fragment's object.</summary>
        public void Begin(Vector2Int coordinates, Transform root)
        {
            _origin = _plan.Region.GetFragmentOrigin(coordinates.x, coordinates.y);
            _props = _plan.GetFragmentProps(coordinates.x, coordinates.y);
            _pools = _plan.GetFragmentPools(coordinates.x, coordinates.y);
            _step = -1;
            var part = new GameObject(PartObjectName);
            part.transform.SetParent(root, false);
            _part = part.transform;
        }

        /// <summary>Builds the next piece of the fragment; false once the fragment is done.</summary>
        public bool Step()
        {
            if (_part == null)
            {
                return false;
            }

            if (_step < 0)
            {
                BuildRubble();
                _step = 0;
                return true;
            }

            while (_step < _props.Count)
            {
                PropPlacement prop = _plan.Props[_props[_step++]];
                if (prop.Kind == PropKind.RubbleBlock)
                {
                    continue;
                }

                BuildProp(prop);
                return true;
            }

            int pool = _step - _props.Count;
            if (pool < _pools.Count)
            {
                BuildPool(_plan.Pools[_pools[pool]]);
                _step++;
                return true;
            }

            _part = null;
            return false;
        }

        /// <summary>Builds a whole fragment at once.</summary>
        public void BuildAll(Vector2Int coordinates, Transform root)
        {
            Begin(coordinates, root);
            while (Step())
            {
            }
        }

        public void DestroyOwnedMeshes()
        {
            foreach (Mesh mesh in _ownedMeshes)
            {
                if (mesh == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Object.Destroy(mesh);
                }
                else
                {
                    Object.DestroyImmediate(mesh);
                }
            }

            _ownedMeshes.Clear();
        }

        // ---- Rubble ----

        private void BuildRubble()
        {
            _rubble.Clear();
            GameObject colliders = null;
            foreach (int index in _props)
            {
                PropPlacement block = _plan.Props[index];
                if (block.Kind != PropKind.RubbleBlock)
                {
                    continue;
                }

                _rubble.Add(block, _origin);
                PropCount++;
                if (!block.Solid)
                {
                    continue;
                }

                if (colliders == null)
                {
                    colliders = NewObject("Rubble Colliders", _part, Vector3.zero, Quaternion.identity);
                }

                GameObject piece = NewObject("Block", colliders.transform, block.Position - _origin, block.Rotation);
                var size = new Vector3(block.Size.x * 0.92f, block.Size.y * 0.92f, block.Size.z * 0.92f);
                AddBox(piece, Vector3.zero, size);
            }

            if (_rubble.BlockCount == 0)
            {
                return;
            }

            var mesh = new Mesh { name = "Rubble" };
            _rubble.ApplyTo(mesh);
            _ownedMeshes.Add(mesh);
            GameObject rubble = NewObject("Rubble", _part, Vector3.zero, Quaternion.identity);
            AddRenderer(rubble, mesh, _wallMaterial, ShadowCastingMode.On);
            Triangles += _rubble.TriangleCount;
        }

        // ---- Props ----

        private void BuildProp(in PropPlacement prop)
        {
            PropCount++;
            if (prop.Kind == PropKind.DeadTree)
            {
                BuildTree(prop);
                return;
            }

            PropModel model = _set.GetModel(prop.Kind);
            if (model == null || !model.IsValid)
            {
                return;
            }

            PropCatalog.Entry entry = PropCatalog.Get(prop.Kind);
            GameObject root = NewObject(prop.Kind.ToString(), _part, prop.Position - _origin, prop.Rotation);
            root.transform.localScale = prop.Scale;
            float openness = _field.GroundOpenness(prop.Position.x, prop.Position.z);
            uint shading = PropShading.Pack(openness, prop.Seed);

            // One renderer per part and level; the LOD group shows one level at a time.
            int levels = 0;
            foreach (PropPart part in model.Parts)
            {
                levels = Mathf.Max(levels, part.Lods.Length);
            }

            // A part with fewer levels than the model keeps showing its coarsest one.
            var lods = new LOD[levels];
            var coarsest = new Renderer[model.Parts.Length];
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
                    GameObject child = NewObject(mesh.name, root.transform, part.Position, part.Rotation);
                    child.transform.localScale = part.Scale;
                    bool shadows = entry.CastsShadows && level < 2;
                    MeshRenderer renderer = AddRenderer(child, mesh, part.Materials, shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
                    renderer.SetShaderUserValue(shading);
                    _renderers.Add(renderer);
                    coarsest[p] = renderer;
                    if (level == 0)
                    {
                        Triangles += TriangleCount(mesh);
                    }
                }

                float height = level == levels - 1 ? entry.CullScreenSize : Mathf.Max(s_lodHeights[Mathf.Min(level, s_lodHeights.Length - 1)], entry.CullScreenSize * 1.5f);
                lods[level] = new LOD(height, _renderers.ToArray());
            }

            LODGroup group = root.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.None;
            group.SetLODs(lods);
            group.RecalculateBounds();

            if (prop.Solid)
            {
                AddSolid(root, prop.Kind, model.Bounds, entry.ColliderShrink);
            }

            if (prop.Kind == PropKind.FirePit)
            {
                BuildFire(root.transform, prop);
            }
        }

        private void AddSolid(GameObject root, PropKind kind, Bounds bounds, Vector2 shrink)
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

                default:
                    AddBox(root, new Vector3(bounds.center.x, height * 0.5f, bounds.center.z), new Vector3(size.x * shrink.x, height, size.z * shrink.x));
                    break;
            }
        }

        private void BuildTree(in PropPlacement prop)
        {
            float height = prop.Scale.y;
            Mesh mesh = _trees.Build(prop.Seed, height);
            _ownedMeshes.Add(mesh);
            GameObject tree = NewObject("Dead Tree", _part, prop.Position - _origin, prop.Rotation);
            MeshRenderer renderer = AddRenderer(tree, mesh, _set.BarkMaterial, ShadowCastingMode.On);
            renderer.SetShaderUserValue(PropShading.Pack(_field.GroundOpenness(prop.Position.x, prop.Position.z), prop.Seed));
            Triangles += _trees.TriangleCount;

            LODGroup group = tree.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.None;
            group.SetLODs(new[] { new LOD(0.004f, new Renderer[] { renderer }) });
            group.RecalculateBounds();

            float radius = DeadTreeMeshBuilder.TrunkRadius(height);
            AddCapsule(tree, new Vector3(0f, height * 0.25f, 0f), radius * 1.2f, height * 0.5f, 1);
        }

        // ---- Fire ----

        private void BuildFire(Transform pit, in PropPlacement prop)
        {
            if (_logMesh == null)
            {
                _logMesh = FireMeshes.BuildLogs();
                _flameMesh = FireMeshes.BuildFlames();
                _ownedMeshes.Add(_logMesh);
                _ownedMeshes.Add(_flameMesh);
            }

            // The fire is not scaled with the stones of the pit.
            GameObject fire = NewObject(prop.Lit ? "Fire" : "Cold Fire", _part, prop.Position - _origin + Vector3.up * 0.02f, prop.Rotation);
            fire.layer = 0;
            MeshRenderer logs = AddRenderer(fire, _logMesh, _set.CharredMaterial, ShadowCastingMode.On);
            logs.SetShaderUserValue(PropShading.Pack(_field.GroundOpenness(prop.Position.x, prop.Position.z), prop.Seed >> 3));
            Triangles += TriangleCount(_logMesh);
            if (!prop.Lit)
            {
                return;
            }

            GameObject flames = NewObject("Flames", fire.transform, Vector3.zero, Quaternion.identity);
            flames.layer = 0;
            MeshRenderer flameRenderer = AddRenderer(flames, _flameMesh, _set.FlameMaterial, ShadowCastingMode.Off);
            flameRenderer.receiveShadows = false;
            flameRenderer.lightProbeUsage = LightProbeUsage.Off;

            GameObject lightObject = NewObject("Light", fire.transform, new Vector3(0f, 0.7f, 0f), Quaternion.identity);
            lightObject.layer = 0;
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = PropFire.LightColor;
            light.intensity = PropFire.LightIntensity;
            light.range = PropFire.LightRange;
            light.shadows = LightShadows.None;
            light.shadowNearPlane = 0.2f;
            light.shadowStrength = 0.85f;
            light.renderMode = LightRenderMode.ForcePixel;

            ParticleSystem embers = BuildEmbers(fire.transform, prop.Seed);

            GameObject sound = NewObject("Crackle", fire.transform, new Vector3(0f, 0.4f, 0f), Quaternion.identity);
            sound.layer = 0;
            AudioClip[] loops = _set.FireLoops;
            AudioClip clip = loops != null && loops.Length > 0 ? loops[(int)(prop.Seed % (uint)loops.Length)] : null;

            PropFire component = fire.AddComponent<PropFire>();
            component.Initialize(light, embers, flameRenderer, sound, clip, prop.Seed);
            Fires.Add(component);
        }

        private ParticleSystem BuildEmbers(Transform fire, uint seed)
        {
            GameObject host = NewObject("Embers", fire, new Vector3(0f, 0.15f, 0f), Quaternion.Euler(-90f, 0f, 0f));
            host.layer = 0;
            ParticleSystem system = host.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false;
            system.randomSeed = seed;

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.18f), new Color(1f, 0.32f, 0.08f));
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 14f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 3, 6, 4, 1.3f) });

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.22f;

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
            RendererCount++;
            return system;
        }

        // ---- Water ----

        private void BuildPool(WaterPool pool)
        {
            PoolCount++;
            Mesh mesh = WaterMeshBuilder.Build(pool, _field, _origin);
            _ownedMeshes.Add(mesh);
            GameObject water = NewObject("Water", _part, Vector3.zero, Quaternion.identity);
            water.layer = 0;
            MeshRenderer renderer = AddRenderer(water, mesh, _set.WaterMaterial, ShadowCastingMode.Off);
            renderer.lightProbeUsage = LightProbeUsage.Off;
            Triangles += TriangleCount(mesh);

            Vector2 centre = pool.Center;
            GameObject sound = NewObject("Drip", _part, new Vector3(centre.x, 0.3f, centre.y) - _origin, Quaternion.identity);
            sound.layer = 0;
            sound.SetActive(false);
            WaterSounds.Add(sound);
        }

        // ---- Helpers ----

        private static GameObject NewObject(string name, Transform parent, Vector3 localPosition, Quaternion localRotation)
        {
            var go = new GameObject(name) { layer = GameLayers.Prop };
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPosition, localRotation);
            return go;
        }

        private MeshRenderer AddRenderer(GameObject go, Mesh mesh, Material material, ShadowCastingMode shadows)
        {
            return AddRenderer(go, mesh, new[] { material }, shadows);
        }

        private MeshRenderer AddRenderer(GameObject go, Mesh mesh, Material[] materials, ShadowCastingMode shadows)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = shadows;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.allowOcclusionWhenDynamic = true;
            RendererCount++;
            return renderer;
        }

        private void AddBox(GameObject go, Vector3 centre, Vector3 size)
        {
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
            ColliderCount++;

            NavMeshObstacle obstacle = go.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = centre;
            obstacle.size = size;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            ObstacleCount++;
        }

        private void AddCapsule(GameObject go, Vector3 centre, float radius, float height, int direction)
        {
            CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = centre;
            capsule.radius = radius;
            capsule.height = Mathf.Max(height, radius * 2f);
            capsule.direction = direction;
            ColliderCount++;

            // The obstacle's capsule always stands upright, so a lying one becomes a box.
            NavMeshObstacle obstacle = go.AddComponent<NavMeshObstacle>();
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
            ObstacleCount++;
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
