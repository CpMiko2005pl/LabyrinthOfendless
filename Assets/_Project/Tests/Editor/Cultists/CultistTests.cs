using System.Collections.Generic;
using LabyrinthOfEndless.Cultists;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Cultists
{
    public sealed class CultistTests
    {
        private const int WorldSeed = 1977;

        [Test]
        public void Plans_AreDeterministic_OnTheMainRoute_AndNeverShallow()
        {
            int deep = 0;
            int processions = 0;
            for (int y = -1; y <= 5; y++)
            {
                for (int x = -2; x <= 2; x++)
                {
                    var coordinates = new Vector2Int(x, y);
                    RegionData region = RegionGenerator.Generate(WorldSeed, coordinates);
                    ProcessionPlan plan = ProcessionPlan.For(region);
                    if (y < CultistRules.MinDepth)
                    {
                        Assert.That(plan, Is.Null, $"no procession in region {coordinates}: too shallow (the start region included)");
                        continue;
                    }

                    deep++;
                    if (plan == null)
                    {
                        continue;
                    }

                    processions++;
                    ProcessionPlan again = ProcessionPlan.For(RegionGenerator.Generate(WorldSeed, coordinates));
                    Assert.That(again.Id, Is.EqualTo(plan.Id), "the same procession on every visit");
                    Assert.That(again.Id, Is.EqualTo(ProcessionPlan.IdOf(WorldSeed, coordinates)));
                    Assert.That(again.Size, Is.EqualTo(plan.Size));
                    Assert.That(again.Start, Is.EqualTo(plan.Start));
                    Assert.That(again.Route, Is.EqualTo(plan.Route));
                    Assert.That(again.Stops, Is.EqualTo(plan.Stops));

                    Assert.That(plan.Size, Is.InRange(CultistRules.MinGroup, CultistRules.MaxGroup));
                    Assert.That(plan.Route.Count, Is.GreaterThanOrEqualTo(ProcessionPlan.MinRouteNodes));
                    Assert.That(plan.Stops.Count, Is.GreaterThanOrEqualTo(2));
                    Assert.That(plan.Stops[0], Is.EqualTo(0), "the walk starts at a ritual stop");
                    Assert.That(plan.Stops[plan.Stops.Count - 1], Is.EqualTo(plan.Route.Count - 1), "and ends at one");
                    for (int i = 0; i < plan.Route.Count; i++)
                    {
                        Assert.That(region.IsOnMainRoute(plan.Route[i].x, plan.Route[i].y), Is.True, "they walk the main route");
                    }

                    for (int m = 0; m < plan.Size; m++)
                    {
                        Assert.That(ProcessionPlan.MemberId(plan.Id, m), Is.Not.EqualTo(plan.Id));
                        Assert.That(ProcessionPlan.MemberId(plan.Id, m), Is.Not.EqualTo(ProcessionPlan.MemberId(plan.Id, m + 1)));
                    }
                }
            }

            Assert.That(processions, Is.InRange(deep * 3 / 10, deep * 9 / 10), "about six deep regions in ten have a procession");
        }

        [Test]
        public void SingleFile_KeepsItsSpacing_AlongABentRoute()
        {
            var route = new ProcessionRoute(new List<Vector3>
            {
                new Vector3(0f, 0f, 0f), new Vector3(6f, 0f, 0f), new Vector3(12f, 0f, 0f),
                new Vector3(12f, 0f, 6f), new Vector3(12f, 0f, 12f), new Vector3(18f, 0f, 12f),
            });
            Assert.That(route.Length, Is.EqualTo(30f).Within(1e-4f));

            for (int direction = -1; direction <= 1; direction += 2)
            {
                float leader = 15f;
                float previous = leader;
                for (int slot = 1; slot < CultistRules.MaxGroup; slot++)
                {
                    float d = ProcessionRoute.SlotDistance(leader, direction, slot, CultistRules.Spacing, route.Length);
                    Assert.That(Mathf.Abs(d - previous), Is.EqualTo(CultistRules.Spacing).Within(1e-4f), "one gap between neighbours");
                    Assert.That(Mathf.Sign(leader - d), Is.EqualTo((float)direction), "the file trails behind the leader");
                    previous = d;
                }
            }

            Assert.That(ProcessionRoute.SlotDistance(1f, 1, 3, CultistRules.Spacing, route.Length), Is.EqualTo(0f), "clamped to the route");
            Assert.That(route.PointAt(15f), Is.EqualTo(new Vector3(12f, 0f, 3f)));
            Assert.That(route.DirectionAt(15f), Is.EqualTo(Vector3.forward));
        }

        [Test]
        public void RitualCircle_SurroundsTheCentre_WithRoomBetween()
        {
            Vector3 centre = new Vector3(4f, 0.2f, -3f);
            for (int count = CultistRules.MinGroup; count <= CultistRules.MaxGroup; count++)
            {
                float radius = ProcessionRoute.RitualRadius(count);
                var slots = new List<Vector3>();
                for (int i = 0; i < count; i++)
                {
                    Vector3 slot = ProcessionRoute.CircleSlot(centre, i, count, radius, 0.7f);
                    Assert.That(Vector3.Distance(slot, centre), Is.EqualTo(radius).Within(1e-4f));
                    foreach (Vector3 other in slots)
                    {
                        Assert.That(Vector3.Distance(slot, other), Is.GreaterThan(1.2f), "room for two bodies");
                    }

                    slots.Add(slot);
                }
            }
        }

        [Test]
        public void Placement_IsNeverInSight_OrNearThePlayer()
        {
            Vector3 eye = new Vector3(0f, 1.6f, 0f);
            Matrix4x4 projection = Matrix4x4.Perspective(60f, 16f / 9f, 0.1f, 1000f);
            Matrix4x4 view = Matrix4x4.TRS(eye, Quaternion.identity, new Vector3(1f, 1f, -1f)).inverse;
            var frustum = new Plane[6];
            GeometryUtility.CalculateFrustumPlanes(projection * view, frustum);

            Assert.That(CultistDirector.OutOfSight(new Vector3(0f, 0f, 90f), eye, frustum), Is.False, "in front, in view");
            Assert.That(CultistDirector.OutOfSight(new Vector3(0f, 0f, -30f), eye, frustum), Is.False, "behind but too close");
            Assert.That(CultistDirector.OutOfSight(new Vector3(0f, 0f, -90f), eye, frustum), Is.True, "behind and far");
            Assert.That(CultistDirector.OutOfSight(new Vector3(90f, 0f, 0f), eye, frustum), Is.True, "to the side and far");
        }

        [Test]
        public void WakePlace_IsAFloorDeadEnd_OffTheRoute_AtAFairDistance()
        {
            int checkedRegions = 0;
            for (int y = 2; y <= 4; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    RegionData region = RegionGenerator.Generate(WorldSeed, new Vector2Int(x, y));
                    IReadOnlyList<Vector2Int> main = region.MainRoute;
                    Vector3 takenAt = region.GetNodeCenter(main[main.Count / 2]);
                    var ranked = new List<Vector2Int>();
                    WakePlaces.Rank(region, takenAt, ranked);
                    Assert.That(ranked, Is.Not.Empty, "a wake place exists");
                    checkedRegions++;

                    float previous = -1f;
                    foreach (Vector2Int node in ranked)
                    {
                        Assert.That(region.IsDeadEnd(node.x, node.y), Is.True);
                        Assert.That(region.IsOnMainRoute(node.x, node.y), Is.False);
                        Assert.That(region.IsHideout(node.x, node.y), Is.False, "never inside a hideout");
                        Assert.That(region.GetChamberIndex(node.x, node.y), Is.EqualTo(-1));
                        Assert.That(region.EnemySpawnNodes, Has.No.Member(node));
                        Assert.That(region.IsFloorTile(MazeMetrics.NodeToTile(node.x), MazeMetrics.NodeToTile(node.y)), Is.True, "never in a wall");
                        Vector3 offset = region.GetNodeCenter(node) - takenAt;
                        float distance = new Vector2(offset.x, offset.z).magnitude;
                        Assert.That(distance, Is.InRange(WakePlaces.MinDistance, WakePlaces.MaxDistance));
                        float score = Mathf.Abs(distance - WakePlaces.IdealDistance);
                        Assert.That(score, Is.GreaterThanOrEqualTo(previous - 1e-4f), "best first");
                        previous = score;
                    }

                    var vetoed = new List<Vector2Int>();
                    WakePlaces.Rank(region, takenAt, vetoed, node => node != ranked[0]);
                    Assert.That(vetoed, Has.No.Member(ranked[0]), "the scene may rule a place out (water, props)");
                }
            }

            Assert.That(checkedRegions, Is.EqualTo(9));
        }

        [Test]
        public void Capture_RespectsOnoWalkModeAndCooldown_AndTakesHalfTheRounds()
        {
            Assert.That(CultistRules.CanCapture(400f, float.NegativeInfinity, false, false, true), Is.True);
            Assert.That(CultistRules.CanCapture(400f, float.NegativeInfinity, true, false, true), Is.False, "never during an Ono episode");
            Assert.That(CultistRules.CanCapture(400f, float.NegativeInfinity, false, true, true), Is.False, "never in walk mode");
            Assert.That(CultistRules.CanCapture(400f, float.NegativeInfinity, false, false, false), Is.False, "not the dead");
            Assert.That(CultistRules.CanCapture(400f, 400f - CultistRules.CaptureCooldown + 1f, false, false, true), Is.False, "once per cooldown");
            Assert.That(CultistRules.CanCapture(400f, 400f - CultistRules.CaptureCooldown, false, false, true), Is.True);

            AssertAmmo(8, 8, 8, 0);
            AssertAmmo(3, 1, 2, 0);
            AssertAmmo(1, 0, 1, 0);
            AssertAmmo(0, 9, 0, 5);
            AssertAmmo(0, 0, 0, 0);
        }

        [Test]
        public void Factions_FightEveryOtherFaction_ButNotTheirOwn()
        {
            var factions = new[] { EnemyFaction.Lost, EnemyFaction.Hunter, EnemyFaction.Cultist };
            foreach (EnemyFaction a in factions)
            {
                foreach (EnemyFaction b in factions)
                {
                    Assert.That(EnemyHostility.IsHostile(a, b), Is.EqualTo(a != b), $"{a} against {b}");
                }
            }

            Assert.That(EnemyHostility.IsHostile(EnemyFaction.Hunter, EnemyFaction.Cultist), Is.True, "Hunters fight Cultists");
            Assert.That(EnemyHostility.IsHostile(EnemyFaction.Cultist, EnemyFaction.Hunter), Is.True, "and back");
            Assert.That(EnemyHostility.IsHostile(EnemyFaction.Lost, EnemyFaction.Cultist), Is.True, "the Lost fight everyone");
        }

        [Test]
        public void Route_MovesWithTheOrigin()
        {
            var route = new ProcessionRoute(new List<Vector3> { Vector3.zero, new Vector3(0f, 0f, 6f), new Vector3(6f, 0f, 6f) });
            Vector3 before = route.PointAt(8f);
            var offset = new Vector3(-384f, 0f, -384f);
            route.Shift(offset);
            Assert.That(route.PointAt(8f), Is.EqualTo(before + offset));
            Assert.That(route.Length, Is.EqualTo(12f).Within(1e-4f));
        }

        [Test]
        public void Rules_GroupsAndHours()
        {
            Assert.That(CultistRules.RegionChance(0), Is.Zero);
            Assert.That(CultistRules.RegionChance(1), Is.Zero);
            Assert.That(CultistRules.RegionChance(CultistRules.MinDepth), Is.GreaterThan(0f));
            for (float roll = 0f; roll < 1f; roll += 0.05f)
            {
                Assert.That(CultistRules.GroupSize(2, roll), Is.InRange(3, 4));
                Assert.That(CultistRules.GroupSize(6, roll), Is.InRange(3, 5));
            }

            Assert.That(CultistRules.GroupSize(6, 0.99f), Is.EqualTo(5));
            Assert.That(CultistRules.ChasersFor(3), Is.EqualTo(2));
            Assert.That(CultistRules.ChasersFor(5), Is.EqualTo(3));
            Assert.That(CultistRules.Walks(0f, false), Is.False, "not by day");
            Assert.That(CultistRules.Walks(0.8f, false), Is.True, "by night");
            Assert.That(CultistRules.Walks(0f, true), Is.True, "the few who walk by day");
            Assert.That(CultistRules.ChantReach(false, 1f), Is.EqualTo(CultistRules.ChantReachWalking));
            Assert.That(CultistRules.ChantReach(true, 1f), Is.GreaterThan(CultistRules.ChantReach(false, 1f)), "a ritual carries farther");
            Assert.That(CultistRules.ChantReach(false, 0.1f), Is.GreaterThan(CultistRules.ChantReach(false, 0.6f)), "and farther still to a troubled head");
        }

        [Test]
        public void Shift_RebuiltRegion_GetsANewProcession_OnItsNewRoute()
        {
            int checkedPlans = 0;
            for (int x = -3; x <= 3 && checkedPlans < 3; x++)
            {
                var coordinates = new Vector2Int(x, 4);
                RegionData rebuilt = RegionGenerator.Generate(WorldSeed, coordinates, 1);
                ProcessionPlan plan = ProcessionPlan.For(rebuilt);
                if (plan == null)
                {
                    continue;
                }

                checkedPlans++;
                Assert.That(plan.Version, Is.EqualTo(1));
                Assert.That(plan.Id, Is.EqualTo(WorldLayout.VersionedId(ProcessionPlan.IdOf(WorldSeed, coordinates), 1)),
                    "those killed in the old layout do not stay dead in the new one");
                Assert.That(plan.Id, Is.Not.EqualTo(ProcessionPlan.IdOf(WorldSeed, coordinates)));
                for (int i = 0; i < plan.Route.Count; i++)
                {
                    Assert.That(rebuilt.IsOnMainRoute(plan.Route[i].x, plan.Route[i].y), Is.True, "they walk the new main route");
                }
            }

            Assert.That(checkedPlans, Is.GreaterThan(0));
        }

        // Play 2026-12-12 (muse12): a closed gate on a loop edge carved the NavMesh, yet the
        // leader had a complete path round the loop and kept moving, so the file detoured
        // instead of turning back. The long way round must count as blocked.
        [Test]
        public void RouteBlocked_DetectsDetourAndStallButNotNormalWalking()
        {
            Assert.That(CultistRules.RouteBlocked(6f, true, 2.6f, 40f), Is.True, "complete path looping far round a shut gate");
            Assert.That(CultistRules.RouteBlocked(4f, true, 2.6f, float.PositiveInfinity), Is.True, "no finite way to the place");
            Assert.That(CultistRules.RouteBlocked(3f, false, 0f, 0f), Is.True, "partial path (bridge gate), standing");
            Assert.That(CultistRules.RouteBlocked(3f, true, 0f, 3f), Is.True, "stopped off its place");
            Assert.That(CultistRules.RouteBlocked(CultistRules.BlockedOffset, false, 0f, 0f), Is.False, "at its place: never blocked");
            Assert.That(CultistRules.RouteBlocked(2f, true, 0f, 100f), Is.False, "close to its place even after a ritual");
            Assert.That(CultistRules.RouteBlocked(3f, true, 1f, 5f), Is.False, "short path round a bend");
            Assert.That(CultistRules.RouteBlocked(4f, true, 2f, 4f), Is.False, "catching up on a short path");
            Assert.That(CultistRules.RouteBlocked(20f, true, 2.6f, 25f), Is.False, "returning from far along the corridors");
        }

        private static void AssertAmmo(int loaded, int reserve, int keptLoaded, int keptReserve)
        {
            CultistRules.AmmoAfterCapture(loaded, reserve, out int l, out int r);
            Assert.That((l, r), Is.EqualTo((keptLoaded, keptReserve)), $"{loaded}+{reserve}");
        }
    }
}
