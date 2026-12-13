using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Notes
{
    /// <summary>
    /// Lays the pages on the ground of the loaded area, at the places <see cref="NoteSites"/>
    /// plans, and lets the player pick one up with E, as loot is picked up. A picked page goes
    /// into the <see cref="NoteJournal"/> and opens in the <see cref="JournalReader"/>.
    /// </summary>
    public sealed class NoteField : MonoBehaviour
    {
        private const float SheetWidth = 0.3f;
        private const float Reach = 3f;
        private const string Prompt = "[E]  Podnieś kartkę";

        private sealed class Sheet
        {
            public GameObject Root;
            public Renderer Renderer;
            public Collider Trigger;
            public NoteSite Site;
            public FieldNote Note;
        }

        private static Mesh s_mesh;
        private static Material s_material;
        private static NoteField s_active;

        private readonly Dictionary<Vector2Int, List<NoteSite>> _plans = new();
        private readonly Dictionary<long, Vector3> _resolved = new();
        private readonly Dictionary<long, Sheet> _sheets = new();
        private readonly Dictionary<Collider, Sheet> _byCollider = new();
        private readonly Stack<Sheet> _pool = new();
        private readonly List<(NoteSite site, Vector3 position)> _present = new();
        private readonly HashSet<long> _presentIds = new();
        private readonly HashSet<string> _reserved = new();
        private readonly List<long> _removed = new();
        private readonly List<Vector2Int> _stalePlans = new();
        private readonly HashSet<Vector2Int> _loadedRegions = new();
        private MaterialPropertyBlock _block;
        private PlayerCharacter _player;
        private Sheet _looking;
        private bool _dirty = true;
        private float _retryAt = float.PositiveInfinity;
        private bool _runBegun;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            PlayerCharacter.Spawned -= Equip;
            PlayerCharacter.Spawned += Equip;
            PlayerSupplies.ExtraPrompt = () => s_active != null && s_active._looking != null ? Prompt : "";
        }

        private static void Equip(PlayerCharacter player)
        {
            if (RunMode.IsWalk || !GameScenes.IsLabyrinthActive || player == null) return;
            var field = new GameObject("Notes").AddComponent<NoteField>();
            field._player = player;
            if (player.Health != null) player.Health.Died += field.OnPlayerDied;
        }

        /// <summary>Pages lying in the loaded area right now.</summary>
        public int SheetCount => _sheets.Count;

        private void OnEnable()
        {
            s_active = this;
            WorldEvents.AreaChanged += Refresh;
            WorldProps.Changed += Refresh;
            WorldEvents.OriginShifted += Shift;
            NoteJournal.Changed += Refresh;
            WorldChanges.Register(WorldChangeKind.NoteTaken, ApplyTaken, HandleTake);
            Refresh();
        }

        // ---- Co-op (docs/multiplayer.md): a page found by anyone goes to everyone's journal ----

        private static void ApplyTaken(WorldChange change)
        {
            var world = MazeWorld.Instance;
            var note = NoteCatalog.Find(change.Text);
            if (world == null || note == null) return;
            NoteJournal.Collect(world.Seed, change.Id, note);
        }

        private static bool HandleTake(WorldChange request)
        {
            var world = MazeWorld.Instance;
            if (world == null || NoteJournal.IsTaken(world.Seed, request.Id) || NoteCatalog.Find(request.Text) == null) return false;
            ApplyTaken(request);
            WorldChanges.Report(request);
            return true;
        }

        private void OnDisable()
        {
            if (s_active == this) s_active = null;
            WorldEvents.AreaChanged -= Refresh;
            WorldProps.Changed -= Refresh;
            WorldEvents.OriginShifted -= Shift;
            NoteJournal.Changed -= Refresh;
            WorldChanges.Unregister(WorldChangeKind.NoteTaken, ApplyTaken);
            _looking = null;
        }

        private void OnDestroy()
        {
            if (_player != null && _player.Health != null) _player.Health.Died -= OnPlayerDied;
        }

        private void OnPlayerDied(DamageInfo damage) => NoteJournal.EndRun();

        private void Refresh() => _dirty = true;

        private void Shift(Vector3 offset)
        {
            foreach (var sheet in _sheets.Values) sheet.Root.transform.position += offset;
            Refresh();
        }

        private void LateUpdate()
        {
            var world = MazeWorld.Instance;
            if (world == null || world.Streamer == null || WorldEvents.Current == null) return;
            if (!_runBegun)
            {
                _runBegun = true;
                NoteJournal.BeginRun(world.Seed);
            }
            if (_dirty || Time.time >= _retryAt) Sync(world);

            _looking = null;
            if (_player == null || _sheets.Count == 0 || !_player.ControlEnabled || _player.Health.IsDead ||
                Time.timeScale <= 0f || JournalReader.HandlesMenuInput) return;
            var eye = _player.Camera.transform;
            if (!Physics.Raycast(eye.position, eye.forward, out var hit, Reach,
                    GameLayers.InteractableMask | GameLayers.WorldMask, QueryTriggerInteraction.Collide) ||
                !_byCollider.TryGetValue(hit.collider, out var sheet)) return;
            _looking = sheet;
            if (InteractKey.WasPressed) PickUp(world, sheet);
        }

        private void PickUp(MazeWorld world, Sheet sheet)
        {
            var note = sheet.Note;
            NoteJournal.Collect(world.Seed, sheet.Site.Id, note);
            var change = new WorldChange(WorldChangeKind.NoteTaken, sheet.Site.Id, region: sheet.Site.Region, text: note.id,
                player: WorldPlayers.Local?.PlayerId ?? 0);
            if (WorldChanges.Submit(change)) WorldChanges.Report(change);
            Release(sheet.Site.Id);
            _looking = null;
            JournalReader.Open(note);
        }

        private void Sync(MazeWorld world)
        {
            _dirty = false;
            _retryAt = float.PositiveInfinity;
            int seed = world.Seed;

            _present.Clear();
            _presentIds.Clear();
            _loadedRegions.Clear();
            foreach (var bundle in world.Streamer.Bundles)
            {
                _loadedRegions.Add(bundle.Coordinates);
                if (bundle.FragmentCount == 0) continue;
                if (!_plans.TryGetValue(bundle.Coordinates, out var plan))
                {
                    plan = NoteSites.Plan(bundle);
                    _plans.Add(bundle.Coordinates, plan);
                }
                foreach (var site in plan)
                {
                    if (!world.Streamer.IsLoaded(new FragmentKey(site.Region, site.Fragment)) ||
                        NoteJournal.IsTaken(seed, site.Id) ||
                        !TryResolve(bundle.Region, site, out var position)) continue;
                    _present.Add((site, position));
                    _presentIds.Add(site.Id);
                }
            }

            _stalePlans.Clear();
            foreach (var region in _plans.Keys)
                if (!_loadedRegions.Contains(region)) _stalePlans.Add(region);
            foreach (var region in _stalePlans)
            {
                foreach (var site in _plans[region]) _resolved.Remove(site.Id);
                _plans.Remove(region);
            }

            // Keep a page where it lies while it is still unread; otherwise give the place the next page.
            _removed.Clear();
            _reserved.Clear();
            foreach (var pair in _sheets)
            {
                if (!_presentIds.Contains(pair.Key) || NoteJournal.Contains(pair.Value.Note) ||
                    !_reserved.Add(pair.Value.Note.id))
                    _removed.Add(pair.Key);
            }
            foreach (var id in _removed) Release(id);

            _present.Sort((a, b) => a.site.Id.CompareTo(b.site.Id));
            foreach (var (site, position) in _present)
            {
                if (!_sheets.TryGetValue(site.Id, out var sheet))
                {
                    var note = NoteJournal.Next(site.Depth, _reserved, site.Id, LandMap.Of(seed, site.Region));
                    if (note == null) continue;
                    _reserved.Add(note.id);
                    sheet = Take(site, note);
                }
                sheet.Root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, site.Yaw, 0f));
            }
        }

        // Finds clear ground for the page among the site's candidates, once its fragment is built.
        private bool TryResolve(RegionData region, NoteSite site, out Vector3 position)
        {
            if (_resolved.TryGetValue(site.Id, out var local))
            {
                position = region.RegionToWorld(local);
                return !float.IsNaN(local.x);
            }

            bool sawGround = false;
            foreach (var candidate in site.Candidates)
            {
                var point = region.RegionToWorld(candidate);
                if (!Physics.Raycast(point + Vector3.up * 1.5f, Vector3.down, out var hit, 2.5f,
                        GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                sawGround = true;
                if (hit.collider.gameObject.layer != GameLayers.Ground || hit.normal.y < 0.9f ||
                    Mathf.Abs(hit.point.y - point.y) > 0.3f || WorldWater.IsInWater(hit.point) ||
                    Physics.CheckSphere(hit.point + Vector3.up * 0.35f, 0.3f,
                        GameLayers.WallMask | GameLayers.PropMask, QueryTriggerInteraction.Ignore)) continue;
                position = hit.point + Vector3.up * 0.004f;
                _resolved[site.Id] = region.WorldToRegion(position);
                return true;
            }

            if (sawGround) _resolved[site.Id] = new Vector3(float.NaN, 0f, 0f);
            else _retryAt = Mathf.Min(_retryAt, Time.time + 0.5f);
            position = default;
            return false;
        }

        private Sheet Take(NoteSite site, FieldNote note)
        {
            var sheet = _pool.Count > 0 ? _pool.Pop() : CreateSheet();
            sheet.Site = site;
            sheet.Note = note;
            float aspect = NoteCatalog.Aspect(note);
            sheet.Root.transform.localScale = new Vector3(SheetWidth, SheetWidth, SheetWidth / aspect);
            // Made here, not in a field initialiser: Unity refuses it during construction.
            _block ??= new MaterialPropertyBlock();
            _block.SetTexture("_BaseMap", NoteCatalog.Picture(note));
            sheet.Renderer.SetPropertyBlock(_block);
            sheet.Root.SetActive(true);
            _sheets.Add(site.Id, sheet);
            _byCollider[sheet.Trigger] = sheet;
            return sheet;
        }

        private void Release(long id)
        {
            if (!_sheets.TryGetValue(id, out var sheet)) return;
            _sheets.Remove(id);
            _byCollider.Remove(sheet.Trigger);
            if (_looking == sheet) _looking = null;
            sheet.Root.SetActive(false);
            sheet.Note = null;
            _pool.Push(sheet);
        }

        private Sheet CreateSheet()
        {
            var root = new GameObject("Note sheet") { layer = GameLayers.Interactable };
            root.transform.SetParent(transform, false);
            root.AddComponent<MeshFilter>().sharedMesh = SheetMesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = SheetMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Easy to aim at: a box a little larger than the page (in the sheet's unit space).
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 0.5f, 0f);
            trigger.size = new Vector3(1.5f, 1f, 1.5f);
            return new Sheet { Root = root, Renderer = renderer, Trigger = trigger };
        }

        /// <summary>A unit page (x and z from -0.5 to 0.5) lying on the ground with gently lifted corners.</summary>
        private static Mesh SheetMesh
        {
            get
            {
                if (s_mesh != null) return s_mesh;
                const int nx = 8, nz = 6;
                var vertices = new Vector3[(nx + 1) * (nz + 1)];
                var uvs = new Vector2[vertices.Length];
                var triangles = new int[nx * nz * 6];
                for (int z = 0, v = 0; z <= nz; z++)
                {
                    for (int x = 0; x <= nx; x++, v++)
                    {
                        float u = (float)x / nx, w = (float)z / nz;
                        float edge = Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(w - 0.5f)) * 2f;
                        // Paper that was folded and dropped: a soft crease and corners that curl up a little.
                        float lift = 0.006f + 0.02f * Mathf.Pow(edge, 3f) * (0.6f + 0.4f * Mathf.Sin(u * 5.1f + w * 2.3f))
                            + 0.006f * (1f - Mathf.Abs(u - 0.5f) * 2f);
                        vertices[v] = new Vector3(u - 0.5f, lift / SheetWidth, w - 0.5f);
                        uvs[v] = new Vector2(u, w);
                    }
                }
                for (int z = 0, t = 0; z < nz; z++)
                {
                    for (int x = 0; x < nx; x++)
                    {
                        int i = z * (nx + 1) + x;
                        triangles[t++] = i;
                        triangles[t++] = i + nx + 1;
                        triangles[t++] = i + 1;
                        triangles[t++] = i + 1;
                        triangles[t++] = i + nx + 1;
                        triangles[t++] = i + nx + 2;
                    }
                }
                s_mesh = new Mesh { name = "Note sheet", vertices = vertices, uv = uvs, triangles = triangles };
                s_mesh.RecalculateNormals();
                s_mesh.RecalculateTangents();
                s_mesh.RecalculateBounds();
                return s_mesh;
            }
        }

        private static Material SheetMaterial
        {
            get
            {
                if (s_material != null) return s_material;
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                s_material = new Material(shader) { name = "Note sheet" };
                s_material.SetFloat("_Smoothness", 0.12f);
                s_material.SetColor("_BaseColor", new Color(0.88f, 0.87f, 0.84f));
                s_material.enableInstancing = false;
                return s_material;
            }
        }
    }
}
