using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// The Shift (DESIGN 3.7): regions far behind the player are rebuilt at a new version. A
    /// rebuilt region is as repeatable as the first one, meets its neighbours at the same gates
    /// and never is the player's region, a neighbour of it or the region of the saved hideout.
    /// </summary>
    public sealed class ShiftTests
    {
        private const int WorldSeed = 1977;

        private static readonly int[] s_worldSeeds = { 1, 1977, -77 };

        private static RegionSettings SmallSettings => new RegionSettings { NodesX = 24, NodesY = 16, MinChambers = 3, MaxChambers = 5, EnemySpawnCount = 4 };

        private static RegionData Small(int worldSeed, Vector2Int coordinates, int version)
        {
            return RegionGenerator.Generate(worldSeed, coordinates, version, SmallSettings);
        }

        // ---- Seeds ----

        [Test]
        public void VersionZero_IsTheRegionAsItWasAlwaysMade()
        {
            for (int y = -3; y <= 3; y++)
            {
                for (int x = -3; x <= 3; x++)
                {
                    var coordinates = new Vector2Int(x, y);
                    Assert.That(WorldLayout.RegionSeed(WorldSeed, coordinates, 0), Is.EqualTo(WorldLayout.RegionSeed(WorldSeed, coordinates)));
                }
            }

            RegionData old = RegionGenerator.Generate(WorldSeed, new Vector2Int(1, 2), SmallSettings);
            RegionData zero = Small(WorldSeed, new Vector2Int(1, 2), 0);
            Assert.That(zero.ContentEquals(old), Is.True, "saves and tests from before the Shift see the same world");
            Assert.That(zero.Version, Is.Zero);
        }

        [Test]
        public void EveryVersion_HasItsOwnSeed()
        {
            var coordinates = new Vector2Int(2, -1);
            var seen = new HashSet<int>();
            for (int version = 0; version < 40; version++)
            {
                int seed = WorldLayout.RegionSeed(WorldSeed, coordinates, version);
                Assert.That(WorldLayout.RegionSeed(WorldSeed, coordinates, version), Is.EqualTo(seed));
                Assert.That(seen.Add(seed), Is.True, $"version {version} repeats an earlier seed");
            }
        }

        [Test]
        public void ARebuiltRegion_IsRepeatable_AndNotTheOldOne([ValueSource(nameof(s_worldSeeds))] int worldSeed)
        {
            var coordinates = new Vector2Int(-2, 3);
            RegionData first = Small(worldSeed, coordinates, 0);
            for (int version = 1; version <= 3; version++)
            {
                RegionData rebuilt = Small(worldSeed, coordinates, version);
                RegionData again = Small(worldSeed, coordinates, version);
                Assert.That(again.ContentEquals(rebuilt), Is.True, $"version {version} came out differently the second time");
                Assert.That(rebuilt.Version, Is.EqualTo(version));
                Assert.That(rebuilt.Seed, Is.EqualTo(WorldLayout.RegionSeed(worldSeed, coordinates, version)));
                Assert.That(rebuilt.Checksum, Is.Not.EqualTo(first.Checksum), $"version {version} looks like the first layout");
                Assert.That(rebuilt.Land, Is.EqualTo(first.Land), "the land of a region never changes");
            }
        }

        [Test]
        public void ARebuiltRegion_MeetsItsNeighboursAtTheSameGates([ValueSource(nameof(s_worldSeeds))] int worldSeed)
        {
            var centre = new Vector2Int(1, 1);
            for (int version = 0; version <= 3; version++)
            {
                RegionData region = Small(worldSeed, centre, version);
                for (int side = 0; side < MazeDirections.Count; side++)
                {
                    var direction = (MazeDirection)side;
                    // The neighbours at other versions than the region itself.
                    RegionData neighbour = Small(worldSeed, WorldLayout.Neighbour(centre, direction), (version + side + 1) % 4);
                    Vector2Int gate = region.GetGateNode(direction);
                    Vector2Int across = neighbour.GetGateNode(MazeDirections.Opposite(direction));
                    if (direction == MazeDirection.North || direction == MazeDirection.South)
                    {
                        Assert.That(across.x, Is.EqualTo(gate.x), $"{direction} gate at version {version}");
                    }
                    else
                    {
                        Assert.That(across.y, Is.EqualTo(gate.y), $"{direction} gate at version {version}");
                    }

                    Assert.That(gate, Is.EqualTo(Small(worldSeed, centre, 0).GetGateNode(direction)), "the gate stays where it was");
                    Assert.That(region.GetPathSteps(gate.x, gate.y), Is.GreaterThanOrEqualTo(0), $"the {direction} gate can be walked to at version {version}");
                    Vector2Int tile = region.GetGateTile(direction);
                    Assert.That(region.IsFloorTile(tile.x, tile.y), Is.True);
                }

                RegionData north = Small(worldSeed, WorldLayout.Neighbour(centre, MazeDirection.North), 5 - version);
                for (int tx = 0; tx < region.TilesX; tx++)
                {
                    AssertSameTile(region, tx, region.TilesY - 1, north, tx, 0);
                }

                RegionData east = Small(worldSeed, WorldLayout.Neighbour(centre, MazeDirection.East), version + 2);
                for (int ty = 0; ty < region.TilesY; ty++)
                {
                    AssertSameTile(region, region.TilesX - 1, ty, east, 0, ty);
                }
            }
        }

        [Test]
        public void TheHomeRegion_RebuiltFarBehind_StillHasItsStartChamberAndRoute()
        {
            for (int version = 1; version <= 3; version++)
            {
                RegionData home = Small(WorldSeed, WorldLayout.Home, version);
                Assert.That(home.StartChamber, Is.Not.Null);
                Assert.That(home.MainRoute[home.MainRoute.Count - 1], Is.EqualTo(home.GetGateNode(MazeDirection.North)));
            }
        }

        private static void AssertSameTile(RegionData a, int ax, int ay, RegionData b, int bx, int by)
        {
            string where = $"{a.Coordinates} v{a.Version} tile {ax},{ay} against {b.Coordinates} v{b.Version} tile {bx},{by}";
            Assert.That(b.IsFloorTile(bx, by), Is.EqualTo(a.IsFloorTile(ax, ay)), where);
            Assert.That(b.GetWallHeight(bx, by), Is.EqualTo(a.GetWallHeight(ax, ay)), where);
            Assert.That(b.IsGateTile(bx, by), Is.EqualTo(a.IsGateTile(ax, ay)), where);
        }

        [Test]
        public void PlaceIds_BelongToOneVersionOfTheirRegion()
        {
            long id = (3L << 44) | (7L << 24) | (1L << 20) | 1234L;
            Assert.That(WorldLayout.VersionedId(id, 0), Is.EqualTo(id), "version 0 keeps the ids of old saves");
            var seen = new HashSet<long> { id };
            for (int version = 1; version < 30; version++)
            {
                long versioned = WorldLayout.VersionedId(id, version);
                Assert.That(seen.Add(versioned), Is.True, $"version {version}");
                Assert.That(versioned & 0xFFFFFFFFFFFL, Is.EqualTo(id & 0xFFFFFFFFFFFL), "row, kind and node stay readable");
            }
        }

        // ---- Which regions change ----

        [Test]
        public void ThePlayersRegion_ItsNeighbours_AndTheSavedHideout_NeverChange()
        {
            var known = new List<Vector2Int>();
            for (int y = -4; y <= 4; y++)
            {
                for (int x = -4; x <= 4; x++)
                {
                    known.Add(new Vector2Int(x, y));
                }
            }

            var player = new Vector2Int(1, 0);
            var safe = new Vector2Int(-3, -2);
            var loaded = new Vector2Int(3, 3);
            var rebuilt = new List<Vector2Int>();
            ShiftPlanner.Plan(known, player, safe, region => region == loaded, rebuilt);

            Assert.That(rebuilt, Is.Not.Empty);
            foreach (Vector2Int region in rebuilt)
            {
                Assert.That(ShiftPlanner.Distance(region, player), Is.GreaterThanOrEqualTo(2), $"{region} is next to the player");
            }

            Assert.That(rebuilt, Has.No.Member(safe));
            Assert.That(rebuilt, Has.No.Member(loaded));
            Assert.That(rebuilt, Has.Member(new Vector2Int(-1, 0)), "two regions away changes");
            Assert.That(rebuilt, Has.No.Member(new Vector2Int(0, 1)), "a diagonal neighbour stays");
            Assert.That(rebuilt, Has.No.Member(new Vector2Int(2, -1)), "a diagonal neighbour stays");
            int expected = known.Count - 9 - 2; // the 3 x 3 around the player, the hideout, the loaded one
            Assert.That(rebuilt.Count, Is.EqualTo(expected));
        }

        [Test]
        public void TheSavedHideout_SurvivesManyShifts()
        {
            var shifts = new WorldShifts(WorldSeed) { SafeRegion = new Vector2Int(0, 0) };
            for (int y = 0; y <= 6; y++)
            {
                shifts.Versions.Touch(new Vector2Int(0, y));
            }

            for (int i = 0; i < 5; i++)
            {
                shifts.Rebuild(new Vector2Int(0, 6), null);
            }

            Assert.That(shifts.Versions.Get(new Vector2Int(0, 0)), Is.Zero, "the hideout of the last save");
            Assert.That(shifts.Versions.Get(new Vector2Int(0, 1)), Is.EqualTo(5));
            Assert.That(shifts.Versions.Get(new Vector2Int(0, 4)), Is.EqualTo(5));
            Assert.That(shifts.Versions.Get(new Vector2Int(0, 5)), Is.Zero, "the neighbour");
            Assert.That(shifts.Versions.Get(new Vector2Int(0, 6)), Is.Zero, "the player's region");
            Assert.That(shifts.Count, Is.EqualTo(5));
        }

        // ---- When ----

        [Test]
        public void Shifts_ComeEvery12To25Minutes_NeverInTheFirst10()
        {
            for (int seed = -20; seed < 80; seed++)
            {
                Assert.That(ShiftSchedule.FirstAt(seed), Is.GreaterThanOrEqualTo(600f));
                for (int index = 0; index < 10; index++)
                {
                    float gap = ShiftSchedule.Interval(seed, index);
                    Assert.That(gap, Is.InRange(12f * 60f, 25f * 60f));
                    Assert.That(ShiftSchedule.Interval(seed, index), Is.EqualTo(gap), "from the seed, not from chance");
                }
            }
        }

        [Test]
        public void TheWarning_Lasts20Seconds_ThenTheWallsMove()
        {
            var shifts = new WorldShifts(WorldSeed);
            var steps = Run(shifts, ShiftSchedule.FirstAt(WorldSeed) + 60f, _ => false);
            Assert.That(steps.Count, Is.EqualTo(2));
            Assert.That(steps[0].step, Is.EqualTo(ShiftStep.WarningStarted));
            Assert.That(steps[0].at, Is.GreaterThanOrEqualTo(ShiftSchedule.FirstAt(WorldSeed)));
            Assert.That(steps[1].step, Is.EqualTo(ShiftStep.Due));
            Assert.That(steps[1].at - steps[0].at, Is.EqualTo(ShiftSchedule.WarningSeconds).Within(0.3f));
            Assert.That(ShiftSchedule.Tremor(10f), Is.GreaterThan(0.3f));
            Assert.That(ShiftSchedule.Tremor(ShiftSchedule.WarningSeconds - 1f), Is.EqualTo(1f).Within(0.01f), "the strongest when the walls move");
            Assert.That(ShiftSchedule.Tremor(0f), Is.Zero);
            Assert.That(ShiftSchedule.Tremor(ShiftSchedule.WarningSeconds + 3f), Is.Zero);
        }

        [Test]
        public void NeverDuringAChaseOrAnEpisodeOfTheOne()
        {
            float first = ShiftSchedule.FirstAt(WorldSeed);
            var shifts = new WorldShifts(WorldSeed);
            // Held from a minute before the Shift falls due until five minutes after it.
            var steps = Run(shifts, first + 600f, clock => clock > first - 60f && clock < first + 300f);
            Assert.That(steps[0].at, Is.GreaterThanOrEqualTo(first + 300f + ShiftSchedule.CalmSeconds - 0.2f), "calm first, then the warning");

            // A chase that starts during the warning holds the walls until it is over.
            shifts = new WorldShifts(WorldSeed);
            steps = Run(shifts, first + 600f, clock => clock > first + 10f && clock < first + 100f);
            Assert.That(steps[0].step, Is.EqualTo(ShiftStep.WarningStarted));
            Assert.That(steps[1].step, Is.EqualTo(ShiftStep.Due));
            Assert.That(steps[1].at, Is.GreaterThanOrEqualTo(first + 100f));
        }

        [Test]
        public void TheSameSeedAndTheSameHistory_GiveTheSameWorld()
        {
            WorldShifts a = Play(WorldSeed);
            WorldShifts b = Play(WorldSeed);
            var versionsA = new List<KeyValuePair<Vector2Int, int>>();
            var versionsB = new List<KeyValuePair<Vector2Int, int>>();
            a.Versions.CopyTo(versionsA);
            b.Versions.CopyTo(versionsB);
            Assert.That(a.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(versionsB, Is.EqualTo(versionsA));
            Assert.That(b.NextAt, Is.EqualTo(a.NextAt));

            bool anyRebuilt = false;
            foreach (KeyValuePair<Vector2Int, int> pair in versionsA)
            {
                anyRebuilt |= pair.Value > 0;
                if (pair.Key.y > 1)
                {
                    continue; // enough to compare a few
                }

                RegionData fromA = Small(WorldSeed, pair.Key, a.Versions.Get(pair.Key));
                RegionData fromB = Small(WorldSeed, pair.Key, b.Versions.Get(pair.Key));
                Assert.That(fromB.ContentEquals(fromA), Is.True, $"region {pair.Key}");
            }

            Assert.That(anyRebuilt, Is.True);
            Assert.That(Play(WorldSeed + 1).NextAt, Is.Not.EqualTo(a.NextAt), "another world shifts on another clock");
        }

        // A run walking north: the regions it knows and the Shifts that come on the clock.
        private static WorldShifts Play(int worldSeed)
        {
            var shifts = new WorldShifts(worldSeed);
            var player = Vector2Int.zero;
            float until = ShiftSchedule.FirstAt(worldSeed) + 2f * ShiftSchedule.MaxIntervalSeconds + 60f;
            for (float clock = 0f; clock < until; clock += 0.5f)
            {
                player.y = (int)(clock / 300f);
                for (int x = -1; x <= 1; x++)
                {
                    shifts.Versions.Touch(new Vector2Int(x, player.y));
                    shifts.Versions.Touch(new Vector2Int(x, player.y + 1));
                }

                if (shifts.Advance(0.5f, false) == ShiftStep.Due)
                {
                    shifts.Rebuild(player, null);
                }
            }

            return shifts;
        }

        private static List<(ShiftStep step, float at)> Run(WorldShifts shifts, float seconds, System.Func<float, bool> holding)
        {
            var steps = new List<(ShiftStep, float)>();
            const float frame = 0.1f;
            for (float clock = 0f; clock < seconds; clock += frame)
            {
                ShiftStep step = shifts.Advance(frame, holding(shifts.Clock));
                if (step != ShiftStep.None)
                {
                    steps.Add((step, shifts.Clock));
                }

                if (step == ShiftStep.Due)
                {
                    shifts.Rebuild(Vector2Int.zero, null);
                }
            }

            return steps;
        }

        // ---- The streamer ----

        [Test]
        public void TheStreamer_LetsARebuiltRegionGo_AndMakesItAgainAtItsNewVersion()
        {
            var root = new GameObject("Shift Test World");
            var streamer = new WorldStreamer(root.transform, WorldSeed, SmallSettings, null, null) { Synchronous = true };
            try
            {
                var far = new Vector2Int(3, 0);
                RegionBundle old = streamer.GetBundleNow(far);
                Assert.That(old.Version, Is.Zero);
                Assert.That(streamer.Versions.Knows(far), Is.True, "a generated region is known to the run");

                // Something of the home region is built: it must not be rebuilt.
                streamer.LoadNow(new FragmentKey(WorldLayout.Home, Vector2Int.zero));
                Assert.That(streamer.IsInUse(WorldLayout.Home), Is.True);
                Assert.That(streamer.ForgetRebuilt(WorldLayout.Home), Is.False);
                Assert.That(streamer.IsInUse(far), Is.False);

                var removed = new List<Vector2Int>();
                streamer.RegionRemoved += bundle => removed.Add(bundle.Coordinates);
                streamer.Versions.Bump(far);
                Assert.That(streamer.ForgetRebuilt(far), Is.True);
                Assert.That(removed, Is.EqualTo(new[] { far }));
                Assert.That(streamer.GetBundle(far), Is.Null);

                RegionBundle rebuilt = streamer.GetBundleNow(far);
                Assert.That(rebuilt.Version, Is.EqualTo(1));
                Assert.That(rebuilt.Region.ContentEquals(Small(WorldSeed, far, 1)), Is.True);
                Assert.That(rebuilt.Region.Checksum, Is.Not.EqualTo(old.Region.Checksum));
            }
            finally
            {
                streamer.UnloadAll();
                streamer.Dispose();
                Object.DestroyImmediate(root);
            }
        }
    }
}
