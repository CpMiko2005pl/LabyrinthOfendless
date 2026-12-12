using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// Checks the arithmetic of re-centring the world: everything moves by the same whole
    /// number of regions, nothing drifts however far the origin travels, and the values that
    /// must not notice (depth, pattern positions, the player's region) do not.
    /// </summary>
    public sealed class OriginShiftTests
    {
        private GameObject _world;
        private WorldStreamer _streamer;

        [SetUp]
        public void CreateWorld()
        {
            _world = new GameObject("Origin Shift Test World");
            _streamer = new WorldStreamer(_world.transform, 1977, null, null, null) { Synchronous = true };
        }

        [TearDown]
        public void DestroyWorld()
        {
            _streamer.UnloadAll();
            _streamer.Dispose();
            Object.DestroyImmediate(_world);
        }

        private static FragmentKey Key(int rx, int ry, int fx, int fy)
        {
            return new FragmentKey(new Vector2Int(rx, ry), new Vector2Int(fx, fy));
        }

        [Test]
        public void AShift_MovesEveryFragmentByTheSameWholeRegions()
        {
            var keys = new List<FragmentKey> { Key(0, 0, 3, 7), Key(0, 1, 3, 0), Key(1, 1, 0, 0), Key(-1, 0, 7, 2) };
            var before = new List<Vector3>();
            foreach (FragmentKey key in keys)
            {
                before.Add(_streamer.LoadNow(key).transform.localPosition);
            }

            Assert.That(before[0], Is.EqualTo(new Vector3(144f, 0f, 336f)));
            Assert.That(before[1], Is.EqualTo(new Vector3(144f, 0f, 384f)), "the neighbour's first row continues where this region ends");

            Vector3 offset = _streamer.Shift(new Vector2Int(0, 1));
            Assert.That(offset, Is.EqualTo(new Vector3(0f, 0f, -384f)), "one region north: the world moves one region south");
            Assert.That(_streamer.OriginRegion, Is.EqualTo(new Vector2Int(0, 1)));
            for (int i = 0; i < keys.Count; i++)
            {
                MazeFragment fragment = _streamer.GetFragment(keys[i]);
                Assert.That(fragment.transform.localPosition, Is.EqualTo(before[i] + offset), keys[i].ToString());
                Assert.That(fragment.transform.localPosition, Is.EqualTo(_streamer.FragmentPosition(keys[i])));
            }

            // The regions know where they lie now, so positions can be turned into tiles as before.
            RegionData north = _streamer.GetBundle(new Vector2Int(0, 1)).Region;
            RegionData home = _streamer.GetBundle(Vector2Int.zero).Region;
            Assert.That(north.WorldOrigin, Is.EqualTo(Vector3.zero));
            Assert.That(home.WorldOrigin, Is.EqualTo(new Vector3(0f, 0f, -384f)));
            Vector3 scene = home.RegionToWorld(home.GetNodeCenter(new Vector2Int(5, 9)));
            Assert.That(scene, Is.EqualTo(new Vector3(34f, 0f, 58f - 384f)));
            Assert.That(home.WorldToNode(scene), Is.EqualTo(new Vector2Int(5, 9)));

            // A fragment loaded after the shift lands in the shifted world.
            MazeFragment late = _streamer.LoadNow(Key(0, 1, 4, 1));
            Assert.That(late.transform.localPosition, Is.EqualTo(new Vector3(192f, 0f, 48f)));
        }

        [Test]
        public void TheOrigin_TravelsFarAndBack_WithoutDrift()
        {
            FragmentKey key = Key(0, 0, 2, 5);
            Vector3 start = _streamer.LoadNow(key).transform.localPosition;

            Vector3 total = Vector3.zero;
            var origin = Vector2Int.zero;
            for (int step = 1; step <= 2000; step++)
            {
                origin += new Vector2Int(step % 7 == 0 ? 1 : 0, 1);
                total += _streamer.Shift(origin);
            }

            Assert.That(_streamer.OriginRegion.y, Is.EqualTo(2000));
            Assert.That(total, Is.EqualTo(new Vector3(-origin.x * 384f, 0f, -2000 * 384f)));
            Assert.That(_streamer.GetFragment(key).transform.localPosition, Is.EqualTo(start + total));

            // What is near the origin stays exact however far the origin is from home.
            FragmentKey near = new FragmentKey(origin, new Vector2Int(1, 1));
            Assert.That(_streamer.LoadNow(near).transform.localPosition, Is.EqualTo(new Vector3(48f, 0f, 48f)));

            Vector3 back = _streamer.Shift(Vector2Int.zero);
            Assert.That(back, Is.EqualTo(-total));
            Assert.That(_streamer.GetFragment(key).transform.localPosition, Is.EqualTo(start), "home again, to the last bit");
        }

        [Test]
        public void Depth_DoesNotJumpWhenTheOriginShifts()
        {
            // Depth is measured from the spawn point toward the Beacon; both the point and the
            // spawn point move with the world.
            var spawnLocal = new Vector3(166f, 0f, 4f);
            var point = new Vector3(120f, 0f, 700f);
            float depth = (point - (_streamer.RegionPosition(WorldLayout.Home) + spawnLocal)).z;

            Vector3 offset = _streamer.Shift(new Vector2Int(-3, 1));
            float after = (point + offset - (_streamer.RegionPosition(WorldLayout.Home) + spawnLocal)).z;
            Assert.That(after, Is.EqualTo(depth));
            Assert.That(depth, Is.EqualTo(696f));
        }

        [Test]
        public void ThePlayersRegion_ChangesOnlyBeyondTheBoundaryWall()
        {
            var grid = new StreamingPlanner.Grid(64, 64);
            var region = new Vector2Int(4, -2);

            // Walking north through the gate: the wall strip belongs to the northern region.
            Assert.That(MazeWorld.TrackRegion(grid, region, new Vector2(100f, 383f)), Is.EqualTo(region));
            Assert.That(MazeWorld.TrackRegion(grid, region, new Vector2(100f, 385f)), Is.EqualTo(region), "inside the gateway");
            Assert.That(MazeWorld.TrackRegion(grid, region, new Vector2(100f, 384f + MazeWorld.BorderAfter + 0.1f)), Is.EqualTo(new Vector2Int(4, -1)), "clear of the wall");

            // Turning back at once does not flip the region: seen from the north the player
            // has to pass the wall again.
            var north = new Vector2Int(4, -1);
            Assert.That(MazeWorld.TrackRegion(grid, north, new Vector2(100f, 1f)), Is.EqualTo(north));
            Assert.That(MazeWorld.TrackRegion(grid, north, new Vector2(100f, -1f)), Is.EqualTo(north));
            Assert.That(MazeWorld.TrackRegion(grid, north, new Vector2(100f, -MazeWorld.BorderBefore - 0.1f)), Is.EqualTo(region));

            // East and west alike, and a jump of several regions lands in the right one.
            Assert.That(MazeWorld.TrackRegion(grid, region, new Vector2(384f + 3.6f, 100f)), Is.EqualTo(new Vector2Int(5, -2)));
            Assert.That(MazeWorld.TrackRegion(grid, region, new Vector2(-1.6f, 100f)), Is.EqualTo(new Vector2Int(3, -2)));
            Assert.That(MazeWorld.TrackRegion(grid, region, new Vector2(800f, -900f)), Is.EqualTo(new Vector2Int(6, -5)));
        }

        [Test]
        public void ThePatternOffset_FollowsTheOriginAndStaysSmall()
        {
            const float Pitch = 384f;
            float period = WorldOrigin.PatternRegions * Pitch;
            Assert.That(WorldOrigin.PatternOffsetFor(Vector2Int.zero, Pitch, Pitch), Is.EqualTo(Vector3.zero));
            Assert.That(WorldOrigin.PatternOffsetFor(new Vector2Int(2, 5), Pitch, Pitch), Is.EqualTo(new Vector3(768f, 0f, 1920f)));
            Assert.That(WorldOrigin.PatternOffsetFor(new Vector2Int(-1, WorldOrigin.PatternRegions), Pitch, Pitch), Is.EqualTo(new Vector3(-384f, 0f, 0f)));

            Vector3 previous = WorldOrigin.PatternOffsetFor(new Vector2Int(0, -200), Pitch, Pitch);
            for (int y = -199; y <= 200; y++)
            {
                Vector3 offset = WorldOrigin.PatternOffsetFor(new Vector2Int(0, y), Pitch, Pitch);
                Assert.That(Mathf.Abs(offset.z), Is.LessThanOrEqualTo(period * 0.5f), "small enough to keep its precision");

                // One region further on, except at the wrap, where it steps back a whole period.
                float step = offset.z - previous.z;
                Assert.That(step == Pitch || step == Pitch - period, Is.True, $"origin {y}: step {step}");
                previous = offset;
            }

            // The period is a multiple of every texture and noise size in use (powers of two and of three).
            Assert.That(period % 9f, Is.Zero);
            Assert.That(period % 512f, Is.Zero);
        }
    }
}
