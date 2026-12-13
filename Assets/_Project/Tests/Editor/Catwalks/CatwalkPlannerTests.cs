using System.Collections.Generic;
using LabyrinthOfEndless.Catwalks;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Catwalks
{
    public sealed class CatwalkPlannerTests
    {
        private const int Seed = 1977;
        private static Dictionary<(Vector2Int, int), RegionBundle> s_bundles;
        private static Dictionary<(Vector2Int, int), List<CatwalkRun>> s_plans;

        private static readonly Vector2Int[] Quarter =
        {
            new Vector2Int(-2, 4), new Vector2Int(-1, 4), new Vector2Int(0, 4), new Vector2Int(1, 4), new Vector2Int(0, 5),
        };

        private static RegionBundle Bundle(Vector2Int region, int version = 0)
        {
            s_bundles ??= new Dictionary<(Vector2Int, int), RegionBundle>();
            if (!s_bundles.TryGetValue((region, version), out RegionBundle bundle))
            {
                bundle = RegionBundle.Generate(Seed, region, version, new RegionSettings());
                s_bundles.Add((region, version), bundle);
            }

            return bundle;
        }

        private static List<CatwalkRun> Plan(Vector2Int region, int version = 0)
        {
            s_plans ??= new Dictionary<(Vector2Int, int), List<CatwalkRun>>();
            if (!s_plans.TryGetValue((region, version), out List<CatwalkRun> plan))
            {
                plan = CatwalkPlanner.Plan(Bundle(region, version));
                s_plans.Add((region, version), plan);
            }

            return plan;
        }

        private static IEnumerable<(RegionBundle bundle, CatwalkRun run)> AllRuns()
        {
            foreach (Vector2Int region in Quarter)
            {
                RegionBundle bundle = Bundle(region);
                foreach (CatwalkRun run in Plan(region))
                {
                    yield return (bundle, run);
                }
            }
        }

        [Test]
        public void WorkerRetriesTransientFailureAndNeverCachesFailureAsEmpty()
        {
            RegionBundle bundle = Bundle(new Vector2Int(0, 4));
            int calls = 0;
            List<CatwalkRun> Recover(RegionBundle source)
            {
                if (++calls == 1) throw new System.OperationCanceledException();
                return CatwalkPlanner.Plan(source);
            }

            var runs = CatwalkPlanner.PlanWithRetry(bundle, Recover, out var failure);
            Assert.That(failure, Is.TypeOf<System.OperationCanceledException>());
            Assert.That(calls, Is.EqualTo(2));
            Assert.That(runs, Is.Not.Empty);
            calls = 0;
            Assert.Throws<System.InvalidOperationException>(() => CatwalkPlanner.PlanWithRetry(bundle, _ =>
            {
                calls++;
                throw new System.InvalidOperationException();
            }, out _));
            Assert.That(calls, Is.EqualTo(2));
        }

        [Test]
        public void OnlyTheHunterQuarterHasCatwalks()
        {
            foreach (Vector2Int region in new[] { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(1, 3) })
            {
                Assert.That(Bundle(region).Region.Land, Is.Not.EqualTo(LandKind.HunterQuarter), "pick other regions for this test");
                Assert.That(Plan(region), Is.Empty, "region " + region);
            }

            int quarter = 0;
            foreach (Vector2Int region in Quarter)
            {
                if (Bundle(region).Region.Land != LandKind.HunterQuarter)
                {
                    continue;
                }

                quarter++;
                Assert.That(Plan(region).Count, Is.InRange(3, CatwalkPlanner.MaxRuns), "region " + region);
            }

            Assert.That(quarter, Is.GreaterThanOrEqualTo(3), "too few Hunter Quarter regions to judge");
        }

        [Test]
        public void PlanIsTheSameEveryTime()
        {
            foreach (Vector2Int region in Quarter)
            {
                List<CatwalkRun> first = Plan(region);
                List<CatwalkRun> again = CatwalkPlanner.Plan(RegionBundle.Generate(Seed, region, new RegionSettings()));
                Assert.That(again.Count, Is.EqualTo(first.Count));
                for (int i = 0; i < first.Count; i++)
                {
                    Assert.That(again[i].Id, Is.EqualTo(first[i].Id));
                    Assert.That(again[i].Segments.Count, Is.EqualTo(first[i].Segments.Count));
                    Assert.That(again[i].Ladders.Count, Is.EqualTo(first[i].Ladders.Count));
                    Assert.That(again[i].Lookout, Is.EqualTo(first[i].Lookout));
                }
            }
        }

        [Test]
        public void RunsAreContinuousAlongTheCrowns()
        {
            int ramps = 0, runs = 0;
            foreach ((RegionBundle bundle, CatwalkRun run) in AllRuns())
            {
                runs++;
                RegionData region = bundle.Region;
                Assert.That(run.SlabCount, Is.InRange(CatwalkPlanner.MinSlabs, CatwalkPlanner.MaxSlabs));
                Assert.That(run.Segments.Count, Is.EqualTo(run.SlabCount * 2 - 1), "slab, pillar, slab ...");
                for (int i = 0; i < run.Segments.Count; i++)
                {
                    CatwalkSegment segment = run.Segments[i];
                    bool pillar = i % 2 == 1;
                    Assert.That(region.IsWallTile(segment.Tile.x, segment.Tile.y), Is.True, "on a wall");
                    Assert.That(segment.Length, Is.EqualTo(pillar ? CatwalkShape.PillarLength : CatwalkShape.SlabLength).Within(0.01f));
                    if (pillar)
                    {
                        Assert.That(segment.Piece == CatwalkPiece.Span || segment.Piece == CatwalkPiece.Ramp, Is.True);
                        Assert.That(Mathf.Abs(segment.Rise), Is.LessThanOrEqualTo(CatwalkPlanner.MaxRise + 0.01f));
                        Assert.That(segment.Piece == CatwalkPiece.Ramp, Is.EqualTo(Mathf.Abs(segment.Rise) > 0.01f));
                        ramps += segment.Piece == CatwalkPiece.Ramp ? 1 : 0;
                        float crown = region.GetWallHeight(segment.Tile.x, segment.Tile.y);
                        Assert.That(crown, Is.LessThanOrEqualTo(Mathf.Max(segment.Start.y, segment.End.y) + 0.01f), "pillar under the ramp");
                    }
                    else
                    {
                        Assert.That(segment.Start.y, Is.EqualTo(region.GetWallHeight(segment.Tile.x, segment.Tile.y)).Within(0.001f), "on its crown");
                        Assert.That(segment.Rise, Is.Zero);
                        bool end = i == 0 || i == run.Segments.Count - 1;
                        if (segment.Piece == CatwalkPiece.Broken)
                        {
                            Assert.That(end, Is.True, "broken only at an end");
                        }
                    }

                    if (i > 0)
                    {
                        Assert.That(Vector3.Distance(run.Segments[i - 1].End, segment.Start), Is.LessThan(0.01f), "joined");
                    }

                    Assert.That(Quaternion.Angle(segment.Rotation, run.Segments[0].Rotation), Is.LessThan(0.1f), "one side of one wall");
                }
            }

            Assert.That(runs, Is.GreaterThan(20));
            Assert.That(ramps, Is.GreaterThan(0), "crowns of different heights are joined");
        }

        [Test]
        public void EveryRunHasALadderToTheFloor()
        {
            int own = 0, scaffold = 0, over = 0;
            foreach ((RegionBundle bundle, CatwalkRun run) in AllRuns())
            {
                RegionData region = bundle.Region;
                Assert.That(run.Ladders.Count, Is.InRange(1, 2));
                foreach (CatwalkLadder ladder in run.Ladders)
                {
                    Vector2Int foot = new Vector2Int(MazeMetrics.WorldToTile(ladder.Foot.x), MazeMetrics.WorldToTile(ladder.Foot.z));
                    Assert.That(region.IsFloorTile(foot.x, foot.y), Is.True, "foot on the floor");
                    Assert.That(ladder.Height, Is.GreaterThan(5f));
                    Assert.That(ladder.Landing.y - ladder.Top.y, Is.InRange(0f, CatwalkShape.SurfaceRise + 0.01f));
                    Assert.That(NearestSurface(run, ladder.Landing), Is.LessThan(0.05f), "landing on the deck");
                    own += ladder.Scaffold ? 0 : 1;
                    scaffold += ladder.Scaffold ? 1 : 0;
                    over += ladder.OverWall ? 1 : 0;
                    if (ladder.Scaffold)
                    {
                        continue;
                    }

                    var footprint = PropFootprint.FromBox(new Vector3(ladder.Foot.x, 1f, ladder.Foot.z), ladder.Rotation, new Vector3(0.6f, 2f, 0.4f));
                    foreach (PropPlacement prop in bundle.Dressing.Props)
                    {
                        Assert.That(prop.Footprint.Overlaps(footprint), Is.False, $"ladder foot in a {prop.Kind}");
                    }
                }
            }

            Assert.That(scaffold, Is.GreaterThan(0));
            Assert.That(own, Is.GreaterThan(0));
            Assert.That(over, Is.GreaterThan(0), "some cross the wall");
        }

        [Test]
        public void SomeRunsEndBrokenOff()
        {
            int broken = 0, total = 0;
            foreach ((RegionBundle _, CatwalkRun run) in AllRuns())
            {
                total++;
                broken += run.BrokenStart || run.BrokenEnd ? 1 : 0;
                if (run.Segments[0].Piece == CatwalkPiece.Broken)
                {
                    Assert.That(run.BrokenStart, Is.True);
                }

                if (run.Segments[run.Segments.Count - 1].Piece == CatwalkPiece.Broken)
                {
                    Assert.That(run.BrokenEnd, Is.True);
                }
            }

            Assert.That(broken, Is.InRange(1, total - 1));
        }

        [Test]
        public void IdsAreUniqueKindTenAndChangeWithTheShift()
        {
            var seen = new HashSet<long>();
            foreach ((RegionBundle bundle, CatwalkRun run) in AllRuns())
            {
                Assert.That(seen.Add(run.Id), Is.True, "duplicate id");
                Assert.That((run.Id >> 20) & 0xF, Is.EqualTo(CatwalkPlanner.SpotKind));
                Assert.That(run.Region, Is.EqualTo(bundle.Coordinates));
                Assert.That(run.Fragments.Count, Is.InRange(1, 4));
            }

            RegionData original = Bundle(Quarter[0]).Region;
            RegionData rebuilt = Bundle(Quarter[0], 1).Region;
            var tile = new Vector2Int(9, 10);
            Assert.That(CatwalkPlanner.IdOf(rebuilt, tile), Is.Not.EqualTo(CatwalkPlanner.IdOf(original, tile)));
        }

        // Distance from a point to the walking surface of the run (its middle line, raised).
        private static float NearestSurface(CatwalkRun run, Vector3 point)
        {
            float best = float.MaxValue;
            foreach (CatwalkSegment segment in run.Segments)
            {
                Vector3 a = segment.Start + Vector3.up * CatwalkShape.SurfaceRise;
                Vector3 b = segment.End + Vector3.up * CatwalkShape.SurfaceRise;
                Vector3 ab = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector3.Distance(point, a + ab * t));
            }

            return best;
        }
    }
}
