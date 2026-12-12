using System;
using LabyrinthOfEndless.Entity;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Entity
{
    public sealed class OnoWorldTests
    {
        [Test]
        public void Placement_FindsNodesAtTheWalkAskedAndNeverInAHideout()
        {
            RegionData region = RegionGenerator.Generate(1977);
            var placement = new OnoPlacement();
            Vector2Int start = region.StartNode;
            int count = placement.Collect(region, start, 30f, 60f);
            Assert.That(count, Is.GreaterThan(5), "a region has corridors 30-60 m from its start");
            int minSteps = Mathf.CeilToInt(30f / MazeMetrics.NodePitch);
            int maxSteps = Mathf.FloorToInt(60f / MazeMetrics.NodePitch);
            foreach (Vector2Int node in placement.Found)
            {
                Assert.That(region.IsHideout(node.x, node.y), Is.False);
                int manhattan = Mathf.Abs(node.x - start.x) + Mathf.Abs(node.y - start.y);
                Assert.That(manhattan, Is.LessThanOrEqualTo(maxSteps), "a walk is never shorter than the grid distance");
            }

            int nearer = placement.Collect(region, start, 0f, 12f);
            Assert.That(nearer, Is.GreaterThan(0));
            foreach (Vector2Int node in placement.Found)
            {
                Assert.That(Mathf.Abs(node.x - start.x) + Mathf.Abs(node.y - start.y), Is.LessThanOrEqualTo(2));
            }

            Assert.That(minSteps, Is.GreaterThan(0));
        }

        [Test]
        public void Placement_AllocatesNothingOnceWarm()
        {
            RegionData region = RegionGenerator.Generate(1978);
            var placement = new OnoPlacement();
            placement.Collect(region, region.StartNode, 30f, 60f);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
            {
                placement.Collect(region, region.StartNode, 30f, 60f);
            }

            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }

        [Test]
        public void Rules_AllocateNothingPerFrame()
        {
            var tuning = new OnoTuning();
            var trail = new OnoTrail();
            var schedule = new OnoSchedule(tuning, 3);
            var conditions = new OnoConditions(1000f, 1f, 30f, 2, false);
            float sink = 0f;
            Run();
            long before = GC.GetAllocatedBytesForCurrentThread();
            Run();
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
            Assert.That(sink, Is.Not.NaN);

            void Run()
            {
                for (int i = 0; i < 1000; i++)
                {
                    float d = i * 0.05f;
                    float range = OnoSight.Range(30f, 1f, 0f, (i & 1) == 0, tuning);
                    bool watched = OnoSight.IsWatched(true, (i & 2) == 0, d, range);
                    sink += OnoRules.Speed(d, false, 2, tuning);
                    sink += OnoRules.TargetDread(OnoPhase.Stalking, 1f, d, false, true, tuning);
                    OnoCover cover = OnoRules.Cover(0.1f, true, true, 0f, false, d, tuning);
                    trail.Tick(cover, 0.016f, !watched, tuning);
                    if (schedule.Tick(0.016f, conditions))
                    {
                        sink += 1f;
                    }

                    sink += LabyrinthOfEndless.Core.Dread.Step(0.3f, 0.8f, 0.016f, 0.3f, 0.025f);
                }
            }
        }

        [Test]
        public void Ground_TallGrassGrowsInGardensButNotInCorridors()
        {
            var tuning = new OnoTuning();
            var ground = new OnoGround();
            int gardens = 0;
            int tall = 0;
            for (int seed = 1977; seed < 1983 && gardens == 0; seed++)
            {
                RegionData region = RegionGenerator.Generate(seed);
                foreach (Chamber chamber in region.Chambers)
                {
                    if (chamber.Kind != ChamberKind.Garden)
                    {
                        continue;
                    }

                    gardens++;
                    Vector3 min = region.RegionToWorld(chamber.WorldMin);
                    Vector3 max = region.RegionToWorld(chamber.WorldMax);
                    for (float x = min.x + 1f; x < max.x - 1f; x += 0.5f)
                    {
                        for (float z = min.z + 1f; z < max.z - 1f; z += 0.5f)
                        {
                            if (ground.IsTallGrass(region, new Vector3(x, 0f, z), tuning))
                            {
                                tall++;
                            }
                        }
                    }
                }

                // Corridors (nodes outside every chamber) never count as tall grass.
                for (int y = 0; y < region.NodesY; y += 3)
                {
                    for (int x = 0; x < region.NodesX; x += 3)
                    {
                        if (region.GetChamberIndex(x, y) < 0)
                        {
                            Vector3 corridor = region.RegionToWorld(region.GetNodeCenter(x, y));
                            Assert.That(ground.IsTallGrass(region, corridor, tuning), Is.False, $"corridor node {x},{y}");
                        }
                    }
                }
            }

            Assert.That(gardens, Is.GreaterThan(0), "a garden in the first regions");
            Assert.That(tall, Is.GreaterThan(20), "tall grass to crouch in");
        }

        [Test]
        public void Director_ShiftMovesTheFigureWithTheWorld()
        {
            OnoDirector director = OnoDirector.Create(5);
            try
            {
                director.Pose(new Vector3(10f, 0f, 20f), new Vector3(0f, 0f, 0f));
                director.Shift(new Vector3(0f, 0f, -384f));
                Assert.That(director.Figure.transform.position, Is.EqualTo(new Vector3(10f, 0f, -364f)));
                Assert.That(director.Figure.gameObject.activeSelf, Is.True);
            }
            finally
            {
                if (director.Figure != null)
                {
                    UnityEngine.Object.DestroyImmediate(director.Figure.gameObject);
                }

                UnityEngine.Object.DestroyImmediate(director.gameObject);
            }
        }
    }
}
