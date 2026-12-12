using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>
    /// Builds one vignette in the loaded world from its layout (<see cref="VignetteCatalog"/>):
    /// the scanned props of the prop set with their levels of detail and their colliders, the
    /// remains models, the chalk tally on the wall. Each piece is set down on the ground and
    /// what hangs on the wall onto the stone (by raycasts against the built fragment), so the
    /// scene sits on the masonry as it really stands.
    /// </summary>
    public sealed class VignetteBuilder
    {
        private const float GroundProbe = 1.5f;
        private const float WallProbe = 1.2f;
        private const float WallHung = 0.3f;
        private const float TallyGap = 0.006f;
        private const float StoneGap = 0.025f;
        private const float TallyQuad = 0.3f;
        private const float TallyStep = 0.2f;
        private const float TallyRow = 0.32f;
        private const int TallyPerRow = 5;
        private static readonly float[] s_lodHeights = { 0.3f, 0.1f };

        private readonly PropSet _props;
        private readonly VignetteSet _set;
        private readonly GameObject _ammoModel;
        private readonly Material _ammoMaterial;
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _triangles = new List<int>();

        public VignetteBuilder(PropSet props, VignetteSet set, GameObject ammoModel, Material ammoMaterial)
        {
            _props = props;
            _set = set;
            _ammoModel = ammoModel;
            _ammoMaterial = ammoMaterial;
        }

        /// <summary>
        /// The vignette's root under <paramref name="parent"/>, and the ammunition to pick up in
        /// it (null when the layout has none or it was taken).
        /// </summary>
        public GameObject Build(RegionData region, VegetationField light, VignetteSite site, Transform parent, bool ammoTaken, out Collider ammo)
        {
            ammo = null;
            Vector3 outward = -MazeDirections.ToVector3(site.Wall);
            Vector3 face = region.RegionToWorld(site.WallFace(region));
            var root = new GameObject("Vignette " + site.Kind + " " + site.Region + " " + site.Node);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(face, Quaternion.LookRotation(outward, Vector3.up));

            // Where the wall's face really is: the masonry is not a plane.
            float wallShift = WallDepth(face + Vector3.up, outward);
            uint seed = (uint)site.Id ^ (uint)(site.Id >> 32);

            IReadOnlyList<VignettePiece> pieces = VignetteCatalog.Pieces(site.Kind);
            for (int i = 0; i < pieces.Count; i++)
            {
                VignettePiece piece = pieces[i];
                Vector3 local = piece.Local + new Vector3(0f, 0f, wallShift);
                bool onWall = piece.Local.y > WallHung && piece.Local.z < WallHung;
                Vector3 regionPoint = site.ToRegion(region, local);
                Vector3 world = region.RegionToWorld(regionPoint);
                if (onWall)
                {
                    // Its own distance off the stone where it hangs.
                    world += outward * (WallDepth(world, outward) + piece.Local.z);
                }
                else
                {
                    world.y = Ground(world) + piece.Local.y;
                }

                Quaternion rotation = site.RotationOf(piece.Yaw) * Quaternion.Euler(0f, 0f, piece.Tilt);
                float openness = light != null ? light.GroundOpenness(regionPoint.x, regionPoint.z) : 0.3f;
                uint shading = PropShading.Pack(openness, seed + (uint)i * 2654435761u);
                switch (piece.Kind)
                {
                    case VignettePieceKind.Prop:
                        BuildProp(piece, root.transform, world, rotation, shading);
                        break;
                    case VignettePieceKind.Skeleton:
                        BuildBody(_set != null ? _set.Skeleton : null, "Skeleton", root.transform, world, rotation, shading);
                        break;
                    case VignettePieceKind.Seated:
                        BuildBody(_set != null ? _set.Seated : null, "Seated", root.transform, world, rotation, shading);
                        break;
                    case VignettePieceKind.Ammo:
                        if (!ammoTaken)
                        {
                            ammo = BuildAmmo(root.transform, world, rotation);
                        }

                        break;
                    case VignettePieceKind.Tally:
                        BuildTally(root.transform, world, outward, site.Days > 0 ? site.Days : piece.Count, seed, 1f);
                        break;
                }
            }

            return root;
        }

        /// <summary>
        /// Sets a tally of <paramref name="count"/> strokes on a face, in groups of five and rows of
        /// five groups, from <paramref name="topLeft"/> (the middle of the first group) to the
        /// right and down as seen from in front; <paramref name="size"/> scales the strokes.
        /// </summary>
        public GameObject BuildTally(Transform parent, Vector3 topLeft, Vector3 outward, int count, uint seed, float size, float gap = TallyGap)
        {
            if (_set == null || _set.Tally == null || count <= 0)
            {
                return null;
            }

            _vertices.Clear();
            _normals.Clear();
            _uvs.Clear();
            _colors.Clear();
            _triangles.Clear();

            // The viewer faces the wall: their right is the frame's left.
            Vector3 right = Vector3.Cross(outward, Vector3.up).normalized;
            int groups = (count + 4) / 5;
            for (int g = 0; g < groups; g++)
            {
                int strokes = Mathf.Min(5, count - g * 5);
                uint look = MazeHash.Hash((int)seed, g, count, 7);
                int tile = strokes == 5 ? 4 + (int)(look % 4) : strokes - 1;
                int column = g % TallyPerRow;
                int row = g / TallyPerRow;
                float jitterX = ((look >> 8) & 0xFF) / 255f * 0.04f - 0.02f;
                float jitterY = ((look >> 16) & 0xFF) / 255f * 0.05f - 0.025f;
                float tilt = (((look >> 24) & 0xFF) / 255f - 0.5f) * 8f;
                Vector3 up = Vector3.Cross(right, outward).normalized;
                Vector3 centre = topLeft + (right * (column * TallyStep + jitterX) - up * (row * TallyRow + jitterY)) * size;
                AddQuad(centre + outward * gap, right, up, outward, TallyQuad * size, tile, tilt, (byte)(look & 0xFF));
            }

            var mesh = new Mesh { name = "Tally" };
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();

            var host = new GameObject("Tally");
            host.transform.SetParent(parent, true);
            host.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            host.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _set.Tally;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            host.AddComponent<OwnedMesh>().Mesh = mesh;
            return host;
        }

        /// <summary>
        /// A block of fallen masonry beside a gate (one of the prop set's dressed rubble blocks,
        /// about 0.75 x 0.55 x 0.5 m), turned to face whoever walks up to the gate, with the
        /// tally on that face. Null when the prop set has no blocks.
        /// </summary>
        public GameObject BuildGateStone(RegionData region, VegetationField light, GateStone stone, Transform parent)
        {
            RubblePiece piece = PickBlock(stone.Id);
            if (piece == null || _props.RubbleMaterial == null)
            {
                return null;
            }

            Vector3 regionPoint = stone.Position(region);
            Vector3 world = region.RegionToWorld(regionPoint);
            world.y = Ground(world);

            // The face looks back into the region, a little turned toward the way through.
            Vector3 toGate = MazeDirections.ToVector3(stone.Side);
            Vector3 inward = Quaternion.Euler(0f, stone.Left ? 18f : -18f, 0f) * -toGate;
            var root = new GameObject("Gate Stone " + stone.Region + " " + stone.Side) { layer = GameLayers.Prop };
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(world, Quaternion.LookRotation(inward, Vector3.up));

            // The block as its file lays it, stretched to the planned size and set on the ground.
            Vector3 target = new Vector3(0.75f, 0.55f, 0.5f);
            Bounds bounds = piece.Bounds;
            Vector3 stretch = new Vector3(target.x / Mathf.Max(bounds.size.x, 0.01f), target.y / Mathf.Max(bounds.size.y, 0.01f), target.z / Mathf.Max(bounds.size.z, 0.01f));
            var block = new GameObject("Block") { layer = GameLayers.Prop };
            block.transform.SetParent(root.transform, false);
            block.transform.localScale = stretch;
            block.transform.localPosition = new Vector3(-bounds.center.x * stretch.x, -bounds.min.y * stretch.y - 0.04f, -bounds.center.z * stretch.z);
            var shape = new GameObject("Mesh") { layer = GameLayers.Prop };
            shape.transform.SetParent(block.transform, false);
            shape.transform.SetLocalPositionAndRotation(piece.Matrix.GetPosition(), piece.Matrix.rotation);
            shape.transform.localScale = piece.Matrix.lossyScale;
            shape.AddComponent<MeshFilter>().sharedMesh = piece.Detailed;
            var renderer = shape.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _props.RubbleMaterial;
            renderer.SetShaderUserValue(PropShading.Pack(light != null ? light.GroundOpenness(regionPoint.x, regionPoint.z) : 0.4f, (uint)stone.Id));
            shape.AddComponent<MeshCollider>().sharedMesh = piece.Detailed;
            Physics.SyncTransforms();

            // The strokes go on the stone where a hand would put them: on the front face, up near
            // the top, found by a ray onto the block itself.
            int strokes = Mathf.Min(stone.Count, 20);
            float size = strokes > 10 ? 0.75f : 1f;
            float across = (Mathf.Min((strokes + 4) / 5, TallyPerRow) - 1) * TallyStep * size;
            Vector3 aim = world + Vector3.up * (target.y * 0.62f) - Vector3.Cross(inward, Vector3.up).normalized * (across * 0.5f);
            Vector3 from = aim + inward * 1.2f;
            Collider own = shape.GetComponent<Collider>();
            if (own.Raycast(new Ray(from, -inward), out RaycastHit hit, 2.4f))
            {
                // The face of a dressed block is rough: the strokes keep a little off it and
                // follow the face as a whole, not the normal of one chip of it.
                BuildTally(root.transform, hit.point, inward, strokes, (uint)stone.Id, size, StoneGap);
            }

            return root;
        }

        private RubblePiece PickBlock(long id)
        {
            RubblePiece[] pieces = _props != null ? _props.RubblePieces : null;
            if (pieces == null || pieces.Length == 0)
            {
                return null;
            }

            int blocks = 0;
            foreach (RubblePiece piece in pieces)
            {
                if (piece != null && piece.Shape == RubbleShape.Block && piece.Detailed != null)
                {
                    blocks++;
                }
            }

            int pick = blocks > 0 ? (int)((ulong)id % (ulong)blocks) : 0;
            foreach (RubblePiece piece in pieces)
            {
                if (piece != null && piece.Shape == RubbleShape.Block && piece.Detailed != null && pick-- == 0)
                {
                    return piece;
                }
            }

            return null;
        }

        /// <summary>How far in front of (+) or behind (-) the given point the wall's face stands along -outward.</summary>
        public static float WallDepth(Vector3 point, Vector3 outward)
        {
            Vector3 from = point + outward * WallProbe;
            if (Physics.Raycast(from, -outward, out RaycastHit hit, WallProbe * 2f, GameLayers.WallMask, QueryTriggerInteraction.Ignore))
            {
                return WallProbe - hit.distance;
            }

            return 0f;
        }

        public static float Ground(Vector3 point)
        {
            Vector3 from = new Vector3(point.x, point.y + GroundProbe, point.z);
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, GroundProbe * 2f, GameLayers.GroundMask, QueryTriggerInteraction.Ignore))
            {
                return hit.point.y;
            }

            return point.y;
        }

        private void AddQuad(Vector3 centre, Vector3 right, Vector3 up, Vector3 outward, float quad, int tile, float tilt, byte grain)
        {
            Quaternion turn = Quaternion.AngleAxis(tilt, outward);
            Vector3 r = turn * right * (quad * 0.5f);
            Vector3 u = turn * up * (quad * 0.5f);
            Vector3 c = centre;
            int start = _vertices.Count;
            _vertices.Add(c - r - u);
            _vertices.Add(c - r + u);
            _vertices.Add(c + r + u);
            _vertices.Add(c + r - u);

            // The atlas holds 4 x 2 tiles, the first row at the top of the picture.
            float xMin = (tile % 4) * 0.25f;
            float yMax = 1f - (tile / 4) * 0.5f;
            _uvs.Add(new Vector2(xMin, yMax - 0.5f));
            _uvs.Add(new Vector2(xMin, yMax));
            _uvs.Add(new Vector2(xMin + 0.25f, yMax));
            _uvs.Add(new Vector2(xMin + 0.25f, yMax - 0.5f));

            // Old chalk: a little weaker than a fresh mark.
            var color = new Color32(grain, 0, 0, 175);
            for (int k = 0; k < 4; k++)
            {
                _normals.Add(outward);
                _colors.Add(color);
            }

            _triangles.Add(start);
            _triangles.Add(start + 1);
            _triangles.Add(start + 2);
            _triangles.Add(start);
            _triangles.Add(start + 2);
            _triangles.Add(start + 3);
        }

        private void BuildProp(VignettePiece piece, Transform parent, Vector3 position, Quaternion rotation, uint shading)
        {
            PropModel model = _props != null ? _props.GetModel(piece.Prop) : null;
            if (model == null || !model.IsValid)
            {
                return;
            }

            PropCatalog.Entry entry = PropCatalog.Get(piece.Prop);
            var root = new GameObject(piece.Prop.ToString()) { layer = GameLayers.Prop };
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, rotation);
            root.transform.localScale = Vector3.one * piece.Scale;

            int levels = 0;
            foreach (PropPart part in model.Parts)
            {
                levels = Mathf.Max(levels, part.Lods.Length);
            }

            var lods = new LOD[levels];
            var coarsest = new Renderer[model.Parts.Length];
            var all = new List<Renderer>();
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

                    var child = new GameObject(part.Lods[level].name) { layer = GameLayers.Prop };
                    child.transform.SetParent(root.transform, false);
                    child.transform.SetLocalPositionAndRotation(part.Position, part.Rotation);
                    child.transform.localScale = part.Scale;
                    child.AddComponent<MeshFilter>().sharedMesh = part.Lods[level];
                    var renderer = child.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = part.Materials;
                    renderer.shadowCastingMode = entry.CastsShadows && level < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    renderer.SetShaderUserValue(shading);
                    _renderers.Add(renderer);
                    all.Add(renderer);
                    coarsest[p] = renderer;
                }

                float height = level == levels - 1 ? entry.CullScreenSize : Mathf.Max(s_lodHeights[Mathf.Min(level, s_lodHeights.Length - 1)], entry.CullScreenSize * 1.5f);
                lods[level] = new LOD(height, _renderers.ToArray());
            }

            LODGroup group = root.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.None;
            group.SetLODs(lods);
            group.RecalculateBounds();

            // Knocked over: rest the lowest point of the prop on the ground.
            if (Mathf.Abs(piece.Tilt) > 1f && all.Count > 0)
            {
                Bounds bounds = all[0].bounds;
                for (int i = 1; i < all.Count; i++)
                {
                    bounds.Encapsulate(all[i].bounds);
                }

                root.transform.position += Vector3.up * (position.y - piece.Local.y - bounds.min.y);
            }

            if (entry.Solid)
            {
                Vector3 size = model.Bounds.size;
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(model.Bounds.center.x, size.y * entry.ColliderShrink.y * 0.5f, model.Bounds.center.z);
                box.size = new Vector3(size.x * entry.ColliderShrink.x, size.y * entry.ColliderShrink.y, size.z * entry.ColliderShrink.x);
            }
        }

        private static void BuildBody(GameObject model, string name, Transform parent, Vector3 position, Quaternion rotation, uint shading)
        {
            if (model == null)
            {
                return;
            }

            GameObject body = Object.Instantiate(model, position, rotation, parent);
            body.name = name;
            foreach (MeshRenderer renderer in body.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.gameObject.layer = GameLayers.Prop;
                renderer.SetShaderUserValue(shading);
            }
        }

        private Collider BuildAmmo(Transform parent, Vector3 position, Quaternion rotation)
        {
            if (_ammoModel == null || _ammoMaterial == null)
            {
                return null;
            }

            var root = new GameObject("Ammo") { layer = GameLayers.Interactable };
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, rotation);
            Mesh mesh = _ammoModel.GetComponentInChildren<MeshFilter>().sharedMesh;
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = _ammoMaterial;
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            Vector3 size = Vector3.Max(mesh.bounds.size, Vector3.one * 0.26f);
            trigger.size = size;
            trigger.center = new Vector3(mesh.bounds.center.x, size.y * 0.5f, mesh.bounds.center.z);
            return trigger;
        }
    }
}
