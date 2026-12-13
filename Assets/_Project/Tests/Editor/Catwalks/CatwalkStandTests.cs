using System.Collections.Generic;
using LabyrinthOfEndless.Catwalks;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Tests.Editor.Catwalks
{
    /// <summary>
    /// Stands the runs of a Hunter Quarter region up (with stand-in meshes), builds the hunters'
    /// NavMesh from their decks and a floor beneath, joins them with the ladders, and walks it.
    /// </summary>
    public sealed class CatwalkStandTests
    {
        private const int Seed = 1977;
        private const int NotCatwalk = NavMesh.AllAreas & ~CatwalkNavMesh.AreaMask;

        private static readonly Vector2Int[] Regions = { new Vector2Int(-1, 4), new Vector2Int(0, 4) };

        private readonly List<Object> _made = new List<Object>();
        private readonly List<NavMeshDataInstance> _meshes = new List<NavMeshDataInstance>();
        private readonly List<NavMeshLinkInstance> _links = new List<NavMeshLinkInstance>();
        private CatwalkResources _resources;

        [SetUp]
        public void SetUp()
        {
            _resources = ScriptableObject.CreateInstance<CatwalkResources>();
            _made.Add(_resources);
            Mesh[] Stub() => new[] { Track(new Mesh()), Track(new Mesh()), Track(new Mesh()) };
            _resources.Walk = Stub();
            _resources.Break = Stub();
            _resources.Span = Stub();
            _resources.SpanOpen = Stub();
            _resources.Ramp05 = Stub();
            _resources.Ramp10 = Stub();
            _resources.Ladder08 = Stub();
            _resources.Ladder10 = Stub();
            _resources.Ladder12 = Stub();
            var material = new Material(Shader.Find("Hidden/InternalErrorShader"));
            _made.Add(material);
            _resources.Materials = new[] { material, material };
        }

        [TearDown]
        public void TearDown()
        {
            foreach (NavMeshLinkInstance link in _links)
            {
                NavMesh.RemoveLink(link);
            }

            foreach (NavMeshDataInstance mesh in _meshes)
            {
                NavMesh.RemoveNavMeshData(mesh);
            }

            for (int i = _made.Count - 1; i >= 0; i--)
            {
                if (_made[i] != null)
                {
                    Object.DestroyImmediate(_made[i]);
                }
            }

            _links.Clear();
            _meshes.Clear();
            _made.Clear();
        }

        [Test]
        public void EveryLadderStandsOnTheFloorAndLandsOnTheDeck()
        {
            foreach ((RegionData region, CatwalkRun run, CatwalkStand stand) in StandAll())
            {
                Assert.That(stand.Ladders.Count, Is.EqualTo(run.Ladders.Count));
                NavMeshLink[] links = stand.GetComponentsInChildren<NavMeshLink>();
                Assert.That(links.Length, Is.EqualTo(run.Ladders.Count), "run " + run.Id.ToString("X"));
                for (int i = 0; i < stand.Ladders.Count; i++)
                {
                    CatwalkLadderStand ladder = stand.Ladders[i];
                    Vector3 foot = stand.ToScene(ladder.Foot);
                    Vector3 landing = stand.ToScene(ladder.Landing);
                    Vector3 top = stand.ToScene(ladder.Top);
                    Assert.That(foot.y, Is.EqualTo(0f).Within(0.01f), "the foot is on the floor");
                    Assert.That(landing.y - top.y, Is.EqualTo(CatwalkShape.SurfaceRise).Within(0.01f), "the landing is on the planks");
                    Assert.That(top.y, Is.InRange(6.9f, 12.1f), "the top is at a crown");
                    Assert.That(links[i].area, Is.EqualTo(CatwalkNavMesh.Area));
                    Assert.That(links[i].bidirectional, Is.True);
                    Assert.That(links[i].transform.TransformPoint(links[i].endPoint), Is.EqualTo(landing).Using(Vector3Comparer(0.01f)));
                    Assert.That(links[i].transform.TransformPoint(links[i].startPoint), Is.EqualTo(foot).Using(Vector3Comparer(0.01f)));
                }
            }
        }

        [Test]
        public void HuntersWalkUpTheLaddersToBothEndsAndNobodyElseDoes()
        {
            var boxes = new List<NavMeshBuildSource>();
            var stands = new List<(CatwalkRun run, CatwalkStand stand)>();
            var bounds = new Bounds();
            bool first = true;
            NavMeshBuildSettings settings = CatwalkNavMesh.BuildSettings();
            foreach ((RegionData region, CatwalkRun run, CatwalkStand stand) in StandAll())
            {
                stand.CollectNavBoxes(boxes, settings.agentRadius);
                stands.Add((run, stand));
                foreach (CatwalkLadderStand ladder in stand.Ladders)
                {
                    Vector3 foot = stand.ToScene(ladder.Foot);
                    if (first)
                    {
                        bounds = new Bounds(foot, Vector3.one);
                        first = false;
                    }

                    bounds.Encapsulate(foot);
                }
            }

            Assert.That(stands.Count, Is.GreaterThan(10), "too few runs to judge");
            bounds.Expand(new Vector3(20f, 0f, 20f));

            // The floor: a patch at y = 0 round every ladder's foot.
            var floor = new List<NavMeshBuildSource>();
            foreach ((CatwalkRun _, CatwalkStand stand) in stands)
            {
                foreach (CatwalkLadderStand ladder in stand.Ladders)
                {
                    Vector3 foot = stand.ToScene(ladder.Foot);
                    floor.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.Box,
                        transform = Matrix4x4.Translate(new Vector3(foot.x, -0.05f, foot.z)),
                        size = new Vector3(5f, 0.1f, 5f),
                        area = 0,
                    });
                }
            }

            Add(NavMeshBuilder.BuildNavMeshData(settings, floor,
                new Bounds(new Vector3(bounds.center.x, 0f, bounds.center.z), new Vector3(bounds.size.x, 2f, bounds.size.z)),
                Vector3.zero, Quaternion.identity));
            Add(NavMeshBuilder.BuildNavMeshData(settings, boxes,
                new Bounds(new Vector3(bounds.center.x, 10f, bounds.center.z), new Vector3(bounds.size.x, 12f, bounds.size.z)),
                Vector3.zero, Quaternion.identity));

            foreach ((CatwalkRun _, CatwalkStand stand) in stands)
            {
                foreach (CatwalkLadderStand ladder in stand.Ladders)
                {
                    _links.Add(NavMesh.AddLink(new NavMeshLinkData
                    {
                        startPosition = stand.ToScene(ladder.Foot),
                        endPosition = stand.ToScene(ladder.Landing),
                        width = 0f,
                        bidirectional = true,
                        area = CatwalkNavMesh.Area,
                        agentTypeID = 0,
                        costModifier = -1f,
                    }));
                }
            }

            var path = new NavMeshPath();
            int checkedEnds = 0;
            foreach ((CatwalkRun run, CatwalkStand stand) in stands)
            {
                string name = "run " + run.Id.ToString("X");
                Vector3 foot = stand.ToScene(stand.Ladders[0].Foot);
                foreach (Vector3 end in Ends(run))
                {
                    Assert.That(NavMesh.SamplePosition(end, out NavMeshHit hit, 0.4f, CatwalkNavMesh.AreaMask), Is.True, name + ": no deck near " + end);
                    Assert.That(hit.mask, Is.EqualTo(CatwalkNavMesh.AreaMask), name + ": the deck is not the catwalk area");
                    Assert.That(NavMesh.CalculatePath(foot, hit.position, NavMesh.AllAreas, path), Is.True, name);
                    Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), name + ": a hunter cannot get from the ladder to " + end);
                    NavMesh.CalculatePath(foot, hit.position, NotCatwalk, path);
                    Assert.That(path.status, Is.Not.EqualTo(NavMeshPathStatus.PathComplete), name + ": somebody other than a hunter got up");
                    checkedEnds++;
                }

                // A ragged end has no floor out to its tip.
                if (run.BrokenEnd)
                {
                    CatwalkSegment last = run.Segments[run.Segments.Count - 1];
                    Vector3 tip = last.End + Vector3.up * CatwalkShape.SurfaceRise;
                    Assert.That(NavMesh.SamplePosition(tip, out _, 0.3f, CatwalkNavMesh.AreaMask), Is.False, name + ": the broken tip is walkable");
                }
            }

            Assert.That(checkedEnds, Is.GreaterThan(20));
        }

        // A metre and a half in from each end of the run, on the planks (past the ragged part of a broken end).
        [Test]
        public void DeckCollidersFollowSlopesAndStopBeforeBrokenEnds()
        {
            int broken = 0;
            foreach (var (region, run, stand) in StandAll())
            {
                int i = 0;
                foreach (BoxCollider box in stand.GetComponentsInChildren<BoxCollider>())
                {
                    if (box.name != "Deck Collider") continue;
                    CatwalkSegment part = run.Segments[i];
                    Vector3 a = region.RegionToWorld(part.Start);
                    Vector3 b = region.RegionToWorld(part.End);
                    Vector3 cut = (b - a).normalized * CatwalkShape.BrokenShort;
                    if (i == 0 && run.BrokenStart) { a += cut; broken++; }
                    if (i == run.Segments.Count - 1 && run.BrokenEnd) { b -= cut; broken++; }
                    Assert.That(box.size.x, Is.EqualTo(Vector3.Distance(a, b)).Within(0.001f));
                    Assert.That(box.transform.position, Is.EqualTo((a + b) / 2 + Vector3.up * CatwalkShape.SurfaceRise)
                        .Using(Vector3Comparer(0.001f)));
                    Assert.That(Mathf.Abs(Vector3.Dot(box.transform.right, (b - a).normalized)), Is.GreaterThan(0.999f));
                    i++;
                }
                Assert.That(i, Is.EqualTo(run.Segments.Count));
            }
            Assert.That(broken, Is.Positive);
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator ShiftDuringBakeAndUnloadLastDeck()
        {
            using var mesh = new CatwalkNavMesh();
            var point = new Vector3(80, 31, 80);
            var offset = new Vector3(-384, 0, 0);
            var boxes = new List<NavMeshBuildSource> { CatwalkNavMesh.Box(point, Quaternion.identity, 8, 3) };
            mesh.MarkDirty();
            mesh.Update(boxes);
            mesh.Shift(offset);
            double end = Time.realtimeSinceStartupAsDouble + 10;
            while (mesh.IsBuilding && Time.realtimeSinceStartupAsDouble < end)
            {
                yield return null;
                mesh.Update(boxes);
            }
            Assert.That(mesh.IsBuilding, Is.False);
            Assert.That(NavMesh.SamplePosition(point, out _, 1, CatwalkNavMesh.AreaMask), Is.False);
            Assert.That(NavMesh.SamplePosition(point + offset, out _, 1, CatwalkNavMesh.AreaMask), Is.True);
            boxes.Clear();
            mesh.MarkDirty();
            mesh.Update(boxes);
            Assert.That(NavMesh.SamplePosition(point + offset, out _, 1, CatwalkNavMesh.AreaMask), Is.False);
        }

        [Test]
        public void BreakingSightRequiresAnotherFullWarningAndOnlyOneShot()
        {
            var warning = new AmbushWarning();
            warning.Begin(0);
            Assert.That(warning.TryFinish(AmbushWarning.Duration - 0.1f), Is.False);
            warning.Cancel(AmbushWarning.Duration - 0.1f);
            Assert.That(warning.TryFinish(5), Is.False);
            warning.Begin(5);
            Assert.That(warning.TryFinish(5 + AmbushWarning.Duration - 0.1f), Is.False);
            Assert.That(warning.TryFinish(5 + AmbushWarning.Duration), Is.True);
            warning.Begin(20);
            Assert.That(warning.TryFinish(30), Is.False);
        }

        [Test]
        public void WarningAndShotAreBothAssigned()
        {
            CatwalkResources kit = CatwalkResources.Load();
            Assert.That(kit.BoardCrack, Is.Not.Null);
            Assert.That(kit.Shot, Is.Not.Null);
        }

        private static IEnumerable<Vector3> Ends(CatwalkRun run)
        {
            CatwalkSegment first = run.Segments[0];
            CatwalkSegment last = run.Segments[run.Segments.Count - 1];
            Vector3 inStart = (first.End - first.Start).normalized;
            Vector3 inEnd = (last.Start - last.End).normalized;
            float startIn = 1.5f + (run.BrokenStart ? CatwalkShape.BrokenShort : 0f);
            float endIn = 1.5f + (run.BrokenEnd ? CatwalkShape.BrokenShort : 0f);
            yield return first.Start + inStart * startIn + Vector3.up * CatwalkShape.SurfaceRise;
            yield return last.End + inEnd * endIn + Vector3.up * CatwalkShape.SurfaceRise;
        }

        private IEnumerable<(RegionData region, CatwalkRun run, CatwalkStand stand)> StandAll()
        {
            var parent = new GameObject("Catwalk test");
            _made.Add(parent);
            foreach (Vector2Int coordinates in Regions)
            {
                RegionBundle bundle = RegionBundle.Generate(Seed, coordinates, 0, new RegionSettings());
                Assume.That(bundle.Region.WorldOrigin, Is.EqualTo(Vector3.zero));
                foreach (CatwalkRun run in CatwalkPlanner.Plan(bundle))
                {
                    yield return (bundle.Region, run, CatwalkStand.Build(run, bundle.Region, _resources, parent.transform));
                }
            }
        }

        private void Add(NavMeshData data)
        {
            _made.Add(data);
            _meshes.Add(NavMesh.AddNavMeshData(data));
        }

        private Mesh Track(Mesh mesh)
        {
            _made.Add(mesh);
            return mesh;
        }

        private static IEqualityComparer<Vector3> Vector3Comparer(float tolerance) =>
            new ToleranceComparer(tolerance);

        private sealed class ToleranceComparer : IEqualityComparer<Vector3>
        {
            private readonly float _tolerance;

            public ToleranceComparer(float tolerance)
            {
                _tolerance = tolerance;
            }

            public bool Equals(Vector3 a, Vector3 b) => (a - b).sqrMagnitude <= _tolerance * _tolerance;

            public int GetHashCode(Vector3 value) => 0;
        }
    }
}
