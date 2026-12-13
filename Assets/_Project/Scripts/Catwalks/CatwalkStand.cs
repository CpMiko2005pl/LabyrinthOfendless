using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Generation;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Catwalks
{
    /// <summary>One ladder of a standing run, in the stand's local space (so it moves with the world).</summary>
    public sealed class CatwalkLadderStand
    {
        internal CatwalkLadderStand(Vector3 foot, Vector3 railFoot, Vector3 top, Vector3 landing, Vector3 outward, bool overWall)
        {
            Foot = foot;
            RailFoot = railFoot;
            Top = top;
            Landing = landing;
            Outward = outward;
            OverWall = overWall;
        }

        /// <summary>On the floor where a climber waits: the link's start.</summary>
        public Vector3 Foot { get; }

        /// <summary>Where the rails stand on the floor.</summary>
        public Vector3 RailFoot { get; }

        /// <summary>Where the rails meet the crown or lean on the deck.</summary>
        public Vector3 Top { get; }

        /// <summary>On the deck's walking surface: the link's end.</summary>
        public Vector3 Landing { get; }

        /// <summary>Horizontal, from the wall toward the climber.</summary>
        public Vector3 Outward { get; }

        public bool OverWall { get; }

        internal NavMeshLink Link { get; set; }
    }

    /// <summary>
    /// A planned <see cref="CatwalkRun"/> standing in the scene: the decks it adds to the dressing's
    /// (gpt3's Walk and Break, the spans, ramps and ladders of catwalks.py, three LODs each), a thin
    /// collider on the Prop layer under every deck and along every ladder, the walkable boxes of the
    /// hunters' NavMesh (<see cref="CatwalkNavMesh"/>) and a NavMeshLink up every ladder.
    /// </summary>
    public sealed class CatwalkStand : MonoBehaviour
    {
        /// <summary>Clear walking strip on a deck: a hunter's middle keeps inside it, its body inside the rails.</summary>
        public const float NavStrip = 0.7f;

        private const float JointOverlap = 0.06f;
        private const float LadderColliderDepth = 0.12f;

        private readonly List<(Vector3 centre, Quaternion rotation, float length, float width)> _boxes =
            new List<(Vector3, Quaternion, float, float)>();

        private readonly List<CatwalkLadderStand> _ladders = new List<CatwalkLadderStand>();

        public CatwalkRun Run { get; private set; }

        public IReadOnlyList<CatwalkLadderStand> Ladders => _ladders;

        /// <summary>Where a lookout keeps watch, in the scene.</summary>
        public Vector3 Lookout => transform.TransformPoint(_lookout);

        private Vector3 _lookout;

        /// <summary>The walkable boxes of this run for the hunters' NavMesh, in the scene.</summary>
        public void CollectNavBoxes(List<NavMeshBuildSource> into, float agentRadius)
        {
            for (int i = 0; i < _boxes.Count; i++)
            {
                (Vector3 centre, Quaternion rotation, float length, float width) = _boxes[i];
                into.Add(CatwalkNavMesh.Box(transform.TransformPoint(centre), rotation, length, width + 2f * agentRadius));
            }
        }

        public Vector3 ToScene(Vector3 local) => transform.TransformPoint(local);

        public static CatwalkStand Build(CatwalkRun run, RegionData region, CatwalkResources resources, Transform parent)
        {
            var root = new GameObject("Catwalk " + run.Id.ToString("X"));
            root.transform.SetParent(parent, false);
            root.transform.position = region.RegionToWorld(run.Segments[0].Start);
            var stand = root.AddComponent<CatwalkStand>();
            stand.Run = run;
            stand._lookout = root.transform.InverseTransformPoint(region.RegionToWorld(run.Lookout));
            for (int i = 0; i < run.Segments.Count; i++)
            {
                stand.AddSegment(region, resources, run, i);
            }

            foreach (CatwalkLadder ladder in run.Ladders)
            {
                stand.AddLadder(region, resources, ladder);
            }

            return stand;
        }

        private void AddSegment(RegionData region, CatwalkResources resources, CatwalkRun run, int index)
        {
            CatwalkSegment segment = run.Segments[index];
            Vector3 start = region.RegionToWorld(segment.Start);
            Vector3 end = region.RegionToWorld(segment.End);
            Vector3 middle = (start + end) * 0.5f;
            Vector3 along = end - start;
            along.y = 0f;
            along.Normalize();

            // The model.
            Mesh[] model = null;
            bool mirrored = segment.Mirrored;
            float pivotY = middle.y;
            switch (segment.Piece)
            {
                case CatwalkPiece.Deck:
                    model = resources.Walk;
                    break;
                case CatwalkPiece.Broken:
                    model = resources.Break;
                    break;
                case CatwalkPiece.Span:
                    model = HasOverWallLadder(run, segment) ? resources.SpanOpen : resources.Span;
                    break;
                case CatwalkPiece.Ramp:
                    model = Mathf.Abs(segment.Rise) < 0.75f ? resources.Ramp05 : resources.Ramp10;
                    pivotY = Mathf.Min(start.y, end.y);
                    // The ramps climb toward their local -x (Blender's +x).
                    Vector3 rising = segment.Rise > 0f ? along : -along;
                    mirrored = Vector3.Dot(segment.Rotation * Vector3.left, rising) < 0f;
                    break;
            }

            if (model != null)
            {
                var piece = new GameObject(segment.Piece.ToString());
                piece.transform.SetParent(transform, false);
                piece.transform.SetPositionAndRotation(new Vector3(middle.x, pivotY, middle.z), segment.Rotation);
                piece.transform.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
                AddLods(piece, model, resources.Materials, CatwalkShape.SlabLength);
            }

            // The walking surface: collider and NavMesh box.
            Vector3 surfaceStart = start + Vector3.up * CatwalkShape.SurfaceRise;
            Vector3 surfaceEnd = end + Vector3.up * CatwalkShape.SurfaceRise;
            bool first = index == 0, last = index == run.Segments.Count - 1;
            Vector3 navStart = surfaceStart;
            Vector3 navEnd = surfaceEnd;
            if (first && run.BrokenStart)
            {
                navStart += along * CatwalkShape.BrokenShort;
            }

            if (last && run.BrokenEnd)
            {
                navEnd -= along * CatwalkShape.BrokenShort;
            }

            Quaternion tilt = SurfaceRotation(segment.Rotation * Vector3.forward, (surfaceEnd - surfaceStart).normalized);
            var deck = new GameObject("Deck Collider") { layer = GameLayers.Prop };
            deck.transform.SetParent(transform, false);
            deck.transform.SetPositionAndRotation((navStart + navEnd) * 0.5f, tilt);
            var box = deck.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -CatwalkShape.DeckThickness * 0.5f, 0f);
            box.size = new Vector3(Vector3.Distance(navStart, navEnd), CatwalkShape.DeckThickness, CatwalkShape.DeckWidth);

            // Only the bake needs overlap at interior seams.
            navStart -= first ? Vector3.zero : along * JointOverlap;
            navEnd += last ? Vector3.zero : along * JointOverlap;
            Quaternion navTilt = SurfaceRotation(segment.Rotation * Vector3.forward, (navEnd - navStart).normalized);
            _boxes.Add((transform.InverseTransformPoint((navStart + navEnd) * 0.5f), navTilt, Vector3.Distance(navStart, navEnd), NavStrip));
        }

        private void AddLadder(RegionData region, CatwalkResources resources, CatwalkLadder ladder)
        {
            Vector3 outward = ladder.Rotation * Vector3.forward;
            Vector3 foot = region.RegionToWorld(ladder.Foot);
            Vector3 top = region.RegionToWorld(ladder.Top);
            Vector3 landing = region.RegionToWorld(ladder.Landing);
            if (Physics.Raycast(foot + Vector3.up * 3f, Vector3.down, out RaycastHit ground, 8f, GameLayers.GroundMask, QueryTriggerInteraction.Ignore))
            {
                foot.y = ground.point.y;
            }

            // The planner puts the climber's spot this far out from where the rails stand.
            Vector3 railFoot = foot - outward * CatwalkShape.LadderApproach;
            if (!ladder.Scaffold)
            {
                float height = top.y - railFoot.y;
                Mesh[] model = resources.LadderFor(height, out float scale);
                Vector3 up = (top - railFoot).normalized;
                Quaternion rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(outward, up).normalized, up);
                var rails = new GameObject("Ladder");
                rails.transform.SetParent(transform, false);
                rails.transform.SetPositionAndRotation(railFoot, rotation);
                rails.transform.localScale = new Vector3(1f, scale, 1f);
                AddLods(rails, model, resources.Materials, height);

                var shell = new GameObject("Ladder Collider") { layer = GameLayers.Prop };
                shell.transform.SetParent(transform, false);
                shell.transform.SetPositionAndRotation(railFoot, rotation);
                var box = shell.AddComponent<BoxCollider>();
                float length = Vector3.Distance(railFoot, top) + 0.9f;
                box.center = new Vector3(0f, length * 0.5f, 0f);
                box.size = new Vector3(CatwalkShape.LadderWidth + 0.1f, length, LadderColliderDepth);
            }

            var anchor = new GameObject("Ladder Link");
            anchor.transform.SetParent(transform, false);
            anchor.transform.SetPositionAndRotation(foot, Quaternion.identity);
            var link = anchor.AddComponent<NavMeshLink>();
            link.agentTypeID = 0;
            link.startPoint = Vector3.zero;
            link.endPoint = landing - foot;
            link.width = 0f;
            link.bidirectional = true;
            link.area = CatwalkNavMesh.Area;
            link.autoUpdate = true;

            var stand = new CatwalkLadderStand(transform.InverseTransformPoint(foot), transform.InverseTransformPoint(railFoot),
                transform.InverseTransformPoint(top), transform.InverseTransformPoint(landing), outward, ladder.OverWall)
            {
                Link = link,
            };
            _ladders.Add(stand);
        }

        private static bool HasOverWallLadder(CatwalkRun run, CatwalkSegment segment)
        {
            Vector3 middle = segment.Middle;
            foreach (CatwalkLadder ladder in run.Ladders)
            {
                if (ladder.OverWall && new Vector2(ladder.Landing.x - middle.x, ladder.Landing.z - middle.z).sqrMagnitude < 0.25f)
                {
                    return true;
                }
            }

            return false;
        }

        // A box turn whose x runs along the surface, z across it (the deck's forward) and y up.
        private static Quaternion SurfaceRotation(Vector3 across, Vector3 along)
        {
            Vector3 up = Vector3.Cross(across, along);
            if (up.y < 0f)
            {
                across = -across;
                up = -up;
            }

            return Quaternion.LookRotation(across, up);
        }

        private static void AddLods(GameObject host, Mesh[] lods, Material[] materials, float size)
        {
            var group = host.AddComponent<LODGroup>();
            var levels = new LOD[lods.Length];
            // Screen heights for a piece of about this size: detail close, the plain one far, gone past ~150 m.
            float[] heights = { 0.22f, 0.07f, 0.018f };
            for (int i = 0; i < lods.Length; i++)
            {
                var child = new GameObject("LOD" + i);
                child.transform.SetParent(host.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = lods[i];
                var renderer = child.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = i == 2 ? ShadowCastingMode.Off : ShadowCastingMode.On;
                levels[i] = new LOD(heights[i] * Mathf.Clamp(4f / Mathf.Max(1f, size), 0.35f, 1.5f), new Renderer[] { renderer });
            }

            group.SetLODs(levels);
            group.RecalculateBounds();
        }
    }
}
