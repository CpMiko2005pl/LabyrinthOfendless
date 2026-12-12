using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Wildlife;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Wildlife
{
    /// <summary>Perches planned from the generated regions: deterministic, high enough, watched from the floor.</summary>
    public sealed class RavenPerchTests
    {
        private const int Seed = 4242;
        private static Dictionary<Vector2Int, RegionBundle> s_bundles;

        private static readonly Vector2Int[] Regions =
        {
            new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(1, 2), new Vector2Int(-1, 3),
        };

        private static RegionBundle Bundle(Vector2Int region)
        {
            s_bundles ??= new Dictionary<Vector2Int, RegionBundle>();
            if (!s_bundles.TryGetValue(region, out RegionBundle bundle))
            {
                bundle = RegionBundle.Generate(Seed, region, new RegionSettings());
                s_bundles.Add(region, bundle);
            }

            return bundle;
        }

        [Test]
        public void TheSameSeedGivesTheSamePerchesAndFlocks()
        {
            foreach (Vector2Int region in Regions)
            {
                RavenPlan first = RavenPerches.Plan(Bundle(region));
                RavenPlan again = RavenPerches.Plan(RegionBundle.Generate(Seed, region, new RegionSettings()));
                Assert.AreEqual(first.Perches.Count, again.Perches.Count, $"region {region}");
                Assert.AreEqual(first.FlockCount, again.FlockCount, $"region {region}");
                for (int i = 0; i < first.Perches.Count; i++)
                {
                    Assert.AreEqual(first.Perches[i].Id, again.Perches[i].Id, $"region {region}, perch {i}");
                    Assert.AreEqual(first.Perches[i].Position, again.Perches[i].Position, $"region {region}, perch {i}");
                    Assert.AreEqual(first.Perches[i].FlockSize, again.Perches[i].FlockSize, $"region {region}, perch {i}");
                }
            }
        }

        [Test]
        public void AnotherSeedGivesOtherPerches()
        {
            RavenPlan a = RavenPerches.Plan(Bundle(new Vector2Int(0, 1)));
            RavenPlan b = RavenPerches.Plan(RegionBundle.Generate(Seed + 1, new Vector2Int(0, 1), new RegionSettings()));
            var ids = new HashSet<Vector3>();
            foreach (RavenPerch perch in a.Perches)
            {
                ids.Add(perch.Position);
            }

            int same = 0;
            foreach (RavenPerch perch in b.Perches)
            {
                same += ids.Contains(perch.Position) ? 1 : 0;
            }

            Assert.That(same, Is.LessThan(b.Perches.Count / 3));
        }

        [Test]
        public void EveryRegionHasFlocksOfThreeToNine()
        {
            foreach (Vector2Int region in Regions)
            {
                RavenPlan plan = RavenPerches.Plan(Bundle(region));
                Assert.That(plan.FlockCount, Is.InRange(RavenPerches.FlocksPerRegion * 2 / 3, RavenPerches.FlocksPerRegion), $"region {region}");
                Assert.That(plan.Perches.Count, Is.GreaterThan(plan.FlockCount + 20), "there are free perches to move to");
                for (int i = 0; i < plan.Perches.Count; i++)
                {
                    int size = plan.Perches[i].FlockSize;
                    if (i < plan.FlockCount)
                    {
                        Assert.That(size, Is.InRange(RavenPerches.MinFlock, RavenPerches.MaxFlock));
                    }
                    else
                    {
                        Assert.That(size, Is.EqualTo(0));
                    }
                }
            }
        }

        [Test]
        public void NoPerchIsLowerThanTheMinimum()
        {
            foreach (Vector2Int region in Regions)
            {
                foreach (RavenPerch perch in RavenPerches.Plan(Bundle(region)).Perches)
                {
                    Assert.That(perch.Height, Is.GreaterThanOrEqualTo(RavenPerches.MinHeight), $"perch {perch.Id} ({perch.Kind})");
                    if (perch.Kind != RavenPerchKind.Tree)
                    {
                        Assert.That(perch.Height, Is.GreaterThanOrEqualTo(RavenPerches.MinHeight));
                    }
                }
            }
        }

        [Test]
        public void WallPerchesSitOnAWallAndWatchAFloor()
        {
            foreach (Vector2Int region in Regions)
            {
                RegionData data = Bundle(region).Region;
                foreach (RavenPerch perch in RavenPerches.Plan(Bundle(region)).Perches)
                {
                    if (perch.Kind != RavenPerchKind.WallTop)
                    {
                        continue;
                    }

                    Vector2Int wall = new Vector2Int(MazeMetrics.WorldToTile(perch.Position.x), MazeMetrics.WorldToTile(perch.Position.z));
                    Assert.That(data.IsWallTile(wall.x, wall.y), Is.True, $"perch {perch.Id} sits on a wall");
                    Assert.That(perch.Position.y, Is.EqualTo(data.GetWallHeight(wall.x, wall.y)).Within(0.001f), "on the wall's top");

                    // Every seat along the perch stays on that wall top, and the floor it looks over is walkable.
                    for (float t = -1f; t <= 1f; t += 0.5f)
                    {
                        Vector3 seat = perch.Position + perch.Along * (perch.HalfLength * t);
                        Assert.That(data.IsWallTile(MazeMetrics.WorldToTile(seat.x), MazeMetrics.WorldToTile(seat.z)), Is.True, "seat on the wall");
                    }

                    Vector3 below = perch.Position + perch.LookOut * 1.5f;
                    Vector2Int floor = new Vector2Int(MazeMetrics.WorldToTile(below.x), MazeMetrics.WorldToTile(below.z));
                    Assert.That(data.IsFloorTile(floor.x, floor.y), Is.True, $"perch {perch.Id} watches a floor");
                    Assert.That(data.IsHideoutRoomTile(floor.x, floor.y), Is.False, "not over a hideout's stone roof");
                }
            }
        }

        [Test]
        public void IdsAreUniqueAndCarryTheirRegion()
        {
            var seen = new HashSet<long>();
            foreach (Vector2Int region in Regions)
            {
                foreach (RavenPerch perch in RavenPerches.Plan(Bundle(region)).Perches)
                {
                    Assert.That(seen.Add(perch.Id), Is.True, $"duplicate id {perch.Id}");
                    Assert.That(perch.Region, Is.EqualTo(region));
                    Assert.That((perch.Id >> 20) & 0xF, Is.EqualTo(RavenPerches.SpotKind));
                }
            }
        }

        [Test]
        public void PerchesKeepTheirDistance()
        {
            foreach (Vector2Int region in Regions)
            {
                IReadOnlyList<RavenPerch> perches = RavenPerches.Plan(Bundle(region)).Perches;
                for (int i = 0; i < perches.Count; i++)
                {
                    for (int j = i + 1; j < perches.Count; j++)
                    {
                        Vector3 d = perches[i].Position - perches[j].Position;
                        Assert.That(new Vector2(d.x, d.z).magnitude, Is.GreaterThanOrEqualTo(RavenPerches.MinSpacing - 0.01f));
                    }
                }
            }
        }

        [Test]
        public void FlocksPreferPerchesOverPreyAndLoot()
        {
            int nearHomes = 0;
            int homes = 0;
            int nearNodes = 0;
            int nodes = 0;
            foreach (Vector2Int region in Regions)
            {
                RegionData data = Bundle(region).Region;
                bool[] lure = RavenPerches.LureMask(data);
                for (int i = 0; i < lure.Length; i++)
                {
                    nodes++;
                    nearNodes += lure[i] ? 1 : 0;
                }

                RavenPlan plan = RavenPerches.Plan(Bundle(region));
                for (int i = 0; i < plan.FlockCount; i++)
                {
                    RavenPerch perch = plan.Perches[i];
                    if (perch.Kind != RavenPerchKind.WallTop)
                    {
                        continue;
                    }

                    homes++;
                    nearHomes += RavenPerches.IsNearPrey(data, lure, perch.Position + perch.LookOut * 1.5f) ? 1 : 0;
                }
            }

            float shareOfFloor = nearNodes / (float)nodes;
            float shareOfFlocks = nearHomes / (float)Mathf.Max(1, homes);
            Assert.That(shareOfFlocks, Is.GreaterThan(shareOfFloor * 1.3f),
                $"{shareOfFlocks:P0} of flocks sit near enemies or loot, which cover {shareOfFloor:P0} of the nodes");
        }

        [Test]
        public void MostFlocksSitLowWhereTheFloorSeesThem()
        {
            int homes = 0;
            int low = 0;
            int high = 0;
            foreach (Vector2Int region in Regions)
            {
                RavenPlan plan = RavenPerches.Plan(Bundle(region));
                for (int i = 0; i < plan.FlockCount; i++)
                {
                    homes++;
                    low += plan.Perches[i].Height <= RavenPerches.LowHeight ? 1 : 0;
                    high += RavenPerches.IsHigh(plan.Perches[i]) ? 1 : 0;
                }
            }

            Assert.That(low, Is.GreaterThanOrEqualTo(6), $"{low} of {homes} flocks sit up to {RavenPerches.LowHeight} m (few low spots exist in the generated regions)");
            Assert.That(high, Is.LessThan(homes), "not every flock sits high");
        }

        [Test]
        public void HighPerchesAreSparse()
        {
            foreach (Vector2Int region in Regions)
            {
                IReadOnlyList<RavenPerch> perches = RavenPerches.Plan(Bundle(region)).Perches;
                for (int i = 0; i < perches.Count; i++)
                {
                    for (int j = i + 1; j < perches.Count; j++)
                    {
                        if (!RavenPerches.IsHigh(perches[i]) || !RavenPerches.IsHigh(perches[j]))
                        {
                            continue;
                        }

                        Vector3 d = perches[i].Centre - perches[j].Centre;
                        Assert.That(new Vector2(d.x, d.z).magnitude, Is.GreaterThanOrEqualTo(RavenPerches.HighSpacing - 0.01f),
                            $"high perches {perches[i].Id} and {perches[j].Id}");
                    }
                }
            }
        }

        [Test]
        public void PropPerchesSitOnTopOfTheirProp()
        {
            int found = 0;
            foreach (Vector2Int region in Regions)
            {
                RegionBundle bundle = Bundle(region);
                foreach (RavenPerch perch in RavenPerches.Plan(bundle).Perches)
                {
                    if (perch.Kind != RavenPerchKind.Prop)
                    {
                        continue;
                    }

                    found++;
                    Assert.That(perch.Height, Is.InRange(RavenPerches.MinHeight, RavenPerches.LowHeight));
                    bool onAProp = false;
                    foreach (var prop in bundle.Dressing.Props)
                    {
                        onAProp |= Mathf.Abs(prop.Top - perch.Position.y) < 0.01f
                            && new Vector2(prop.Position.x - perch.Position.x, prop.Position.z - perch.Position.z).magnitude < 0.01f;
                    }

                    Assert.That(onAProp, Is.True, $"perch {perch.Id} sits on the top of a prop");
                    Assert.That(Mathf.Abs(Vector3.Dot(perch.Along, perch.LookOut)), Is.LessThan(0.01f));
                }
            }

            Assert.That(found, Is.GreaterThan(0), "the test regions have statues, boulders or trunks to sit on");
        }

        [Test]
        public void TreeSeatsAreOnUpperBranches()
        {
            var vertices = new List<Vector3> { new Vector3(0f, 9f, 0.5f), new Vector3(0.1f, 9.1f, 0.5f), new Vector3(1f, 8f, 0f), new Vector3(0f, 2f, 0f), new Vector3(2f, 8.5f, 1f) };
            var normals = new List<Vector3> { Vector3.up, Vector3.up, Vector3.down, Vector3.up, Vector3.up };
            var shape = new RavenPerch.TreeShape(1u, 10f, 1f, 0f, Quaternion.identity, false);
            Vector3[] seats = RavenTreeSeats.Pick(vertices, normals, shape, new Vector3(100f, 0f, 50f), 7u, new List<Vector3>());
            Assert.That(seats.Length, Is.EqualTo(2), "one of two close points, the downward face and the low point are left out");
            foreach (Vector3 seat in seats)
            {
                Assert.That(seat.y, Is.GreaterThanOrEqualTo(RavenPerches.LowestSeat));
                Assert.That(seat.x, Is.GreaterThan(99f), "seats are moved to the tree's foot");
            }
        }
    }
}
