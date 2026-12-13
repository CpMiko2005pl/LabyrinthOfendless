using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Lands;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// The land model: which land a region is (a pure function of the world seed and the
    /// coordinates), the start region, the shares of the rows, and the event that tells the
    /// game the player has walked into another land.
    /// </summary>
    public sealed class LandTests
    {
        private static readonly int[] s_seeds = { 1977, 1, -42, 123456789, 20261212 };

        private readonly List<(LandKind previous, LandKind now)> _changes = new List<(LandKind, LandKind)>();

        [SetUp]
        public void Listen()
        {
            LandMap.HomeOverride = null;
            _changes.Clear();
            WorldEvents.LandChanged += OnLandChanged;
        }

        [TearDown]
        public void StopListening()
        {
            WorldEvents.LandChanged -= OnLandChanged;
            LandMap.HomeOverride = null;
        }

        private void OnLandChanged(LandKind previous, LandKind now)
        {
            _changes.Add((previous, now));
        }

        [Test]
        public void TheMapping_IsDeterministic()
        {
            foreach (int seed in s_seeds)
            {
                for (int y = -3; y <= 9; y++)
                {
                    for (int x = -12; x <= 12; x++)
                    {
                        var region = new Vector2Int(x, y);
                        LandKind first = LandMap.Of(seed, region);
                        Assert.That(LandMap.Of(seed, region), Is.EqualTo(first), $"seed {seed}, region {region}");
                    }
                }
            }
        }

        [Test]
        public void TheStartRegion_AndEverythingBehindIt_AreOvergrownWalls()
        {
            foreach (int seed in s_seeds)
            {
                Assert.That(LandMap.Of(seed, Vector2Int.zero), Is.EqualTo(LandKind.OvergrownWalls), $"seed {seed}");
                for (int x = -20; x <= 20; x++)
                {
                    for (int y = -6; y <= 0; y++)
                    {
                        Assert.That(LandMap.Of(seed, new Vector2Int(x, y)), Is.EqualTo(LandKind.OvergrownWalls), $"seed {seed}, region {x},{y}");
                    }
                }
            }
        }

        [Test]
        public void TheRows_HaveTheirLands()
        {
            int[] rowOne = new int[LandMap.Count];
            int[] forest = new int[LandMap.Count];
            int[] quarter = new int[LandMap.Count];
            int[] ash = new int[LandMap.Count];
            int[] deep = new int[LandMap.Count];
            int[] pale = new int[LandMap.Count];
            int[] abyss = new int[LandMap.Count];
            foreach (int seed in s_seeds)
            {
                for (int x = -100; x < 100; x++)
                {
                    rowOne[(int)LandMap.Of(seed, new Vector2Int(x, 1))]++;
                    forest[(int)LandMap.Of(seed, new Vector2Int(x, 2))]++;
                    forest[(int)LandMap.Of(seed, new Vector2Int(x, 3))]++;
                    quarter[(int)LandMap.Of(seed, new Vector2Int(x, 4 + (x + 100) % 3))]++;
                    ash[(int)LandMap.Of(seed, new Vector2Int(x, 7 + (x + 100) % 3))]++;
                    deep[(int)LandMap.Of(seed, new Vector2Int(x, 10))]++;
                    pale[(int)LandMap.Of(seed, new Vector2Int(x, 11 + (x & 3)))]++;
                    abyss[(int)LandMap.Of(seed, new Vector2Int(x, 16 + (x & 7)))]++;
                }
            }

            float rowOneCount = s_seeds.Length * 200f;
            Assert.That(rowOne[(int)LandKind.MistyMarshes] / rowOneCount, Is.InRange(0.65f, 0.85f), "row 1 is mostly marsh");
            Assert.That(rowOne[(int)LandKind.OvergrownWalls] / rowOneCount, Is.InRange(0.15f, 0.35f), "some columns of row 1 stay overgrown");
            Assert.That(rowOne[(int)LandKind.DeadForest], Is.Zero, "no forest in row 1");

            float forestCount = rowOneCount * 2f;
            Assert.That(forest[(int)LandKind.DeadForest] / forestCount, Is.InRange(0.6f, 0.8f), "rows 2 and 3 are mostly dead forest");
            Assert.That(forest[(int)LandKind.MistyMarshes] / forestCount, Is.InRange(0.2f, 0.4f), "with marsh pockets");
            Assert.That(forest[(int)LandKind.OvergrownWalls], Is.Zero);

            Assert.That(quarter[(int)LandKind.HunterQuarter] / rowOneCount, Is.InRange(.72f, .84f));
            Assert.That(quarter[(int)LandKind.DeadForest] + quarter[(int)LandKind.HunterQuarter], Is.EqualTo(rowOneCount));

            // Rows 7-9: mostly Popielisko, every fourth region staying with the hunters, nothing else.
            Assert.That(ash[(int)LandKind.Popielisko] / rowOneCount, Is.InRange(0.68f, 0.82f), "rows 7-9 are mostly Popielisko");
            Assert.That(ash[(int)LandKind.HunterQuarter] / rowOneCount, Is.InRange(0.18f, 0.32f), "every fourth stays with the hunters");
            Assert.That(ash[(int)LandKind.Popielisko] + ash[(int)LandKind.HunterQuarter], Is.EqualTo(rowOneCount));

            // Row 10 keeps muse10's mapping exactly: the three deep lands mix evenly.
            foreach (LandKind land in new[] { LandKind.Popielisko, LandKind.HunterQuarter, LandKind.DeadForest })
            {
                Assert.That(deep[(int)land] / rowOneCount, Is.InRange(0.27f, 0.40f), $"row 10 mixes the deep lands: {land}");
            }

            Assert.That(deep[(int)LandKind.OvergrownWalls] + deep[(int)LandKind.MistyMarshes] + deep[(int)LandKind.BladeMury], Is.Zero);

            // Rows 11-14 keep muse11's mapping exactly: Blade Mury take 55%, the deep
            // lands share the rest, and Głębia does not occur yet.
            Assert.That(pale[(int)LandKind.BladeMury] / rowOneCount, Is.InRange(0.48f, 0.62f), "rows 11-14 are mostly Blade Mury");
            foreach (LandKind land in new[] { LandKind.Popielisko, LandKind.HunterQuarter, LandKind.DeadForest })
            {
                Assert.That(pale[(int)land] / rowOneCount, Is.InRange(0.09f, 0.21f), $"the deep lands still occur past row 11: {land}");
            }

            Assert.That(pale[(int)LandKind.OvergrownWalls] + pale[(int)LandKind.MistyMarshes] + pale[(int)LandKind.Glebia], Is.Zero);

            // From row 16 (about 6 km) Głębia takes 55%; the four deep lands share the rest.
            Assert.That(abyss[(int)LandKind.Glebia] / rowOneCount, Is.InRange(0.48f, 0.62f), "rows 16+ are mostly Głębia");
            foreach (LandKind land in new[] { LandKind.BladeMury, LandKind.Popielisko, LandKind.HunterQuarter, LandKind.DeadForest })
            {
                Assert.That(abyss[(int)land] / rowOneCount, Is.InRange(0.06f, 0.17f), $"the deep lands still occur past row 16: {land}");
            }

            Assert.That(abyss[(int)LandKind.OvergrownWalls] + abyss[(int)LandKind.MistyMarshes], Is.Zero);
        }

        [Test]
        public void TheSeed_ChangesWhichColumnsAreMarsh()
        {
            int differ = 0;
            for (int x = -50; x < 50; x++)
            {
                if (LandMap.Of(1977, new Vector2Int(x, 1)) != LandMap.Of(1978, new Vector2Int(x, 1)))
                {
                    differ++;
                }
            }

            Assert.That(differ, Is.GreaterThan(10));
        }

        [Test]
        public void TheOverride_ChangesOnlyTheStartRegion()
        {
            LandMap.HomeOverride = LandKind.MistyMarshes;
            Assert.That(LandMap.Of(1977, Vector2Int.zero), Is.EqualTo(LandKind.MistyMarshes));
            Assert.That(LandMap.Of(1977, new Vector2Int(1, 0)), Is.EqualTo(LandKind.OvergrownWalls));
            Assert.That(LandMap.Of(1977, new Vector2Int(0, -1)), Is.EqualTo(LandKind.OvergrownWalls));
            Assert.That(RegionGenerator.Generate(1977).Land, Is.EqualTo(LandKind.MistyMarshes), "the generator honours it");

            LandMap.HomeOverride = null;
            Assert.That(LandMap.Of(1977, Vector2Int.zero), Is.EqualTo(LandKind.OvergrownWalls));
        }

        [Test]
        public void ARegion_KnowsItsLand()
        {
            for (int x = -2; x <= 2; x++)
            {
                var coordinates = new Vector2Int(x, 1);
                Assert.That(RegionGenerator.Generate(1977, coordinates).Land, Is.EqualTo(LandMap.Of(1977, coordinates)));
            }
        }

        [Test]
        public void TheTracker_FollowsTheRegions_AndTellsWhenTheLandChanges()
        {
            const int seed = 1977;
            Vector2Int marsh = FindRegion(seed, 1, LandKind.MistyMarshes);
            Vector2Int overgrown = FindRegion(seed, 1, LandKind.OvergrownWalls);

            var tracker = new LandTracker(seed, Vector2Int.zero);
            Assert.That(tracker.Current, Is.EqualTo(LandKind.OvergrownWalls));

            Assert.That(tracker.Enter(new Vector2Int(1, 0)), Is.False, "same land, no event");
            Assert.That(_changes, Is.Empty);

            Assert.That(tracker.Enter(marsh), Is.True);
            Assert.That(tracker.Current, Is.EqualTo(LandKind.MistyMarshes));
            Assert.That(tracker.Region, Is.EqualTo(marsh));
            Assert.That(_changes, Is.EqualTo(new List<(LandKind, LandKind)> { (LandKind.OvergrownWalls, LandKind.MistyMarshes) }));

            Assert.That(tracker.Enter(overgrown), Is.True);
            Assert.That(tracker.Enter(new Vector2Int(overgrown.x, 0)), Is.False, "overgrown to overgrown");
            Assert.That(_changes.Count, Is.EqualTo(2));
            Assert.That(_changes[1], Is.EqualTo((LandKind.MistyMarshes, LandKind.OvergrownWalls)));
        }

        // FNV-1a fingerprints of the pre-quarter mapping, including negative columns.
        [TestCase(1977, 2515151555u)]
        [TestCase(-42, 3894134211u)]
        [TestCase(123456789, 608074425u)]
        public void FirstFourRowsKeepTheirLands(int seed, uint expected)
        {
            uint hash = 2166136261u;
            for (int y = -1; y <= 3; y++)
                for (int x = -48; x <= 48; x++)
                    hash = unchecked((hash ^ (uint)LandMap.Of(seed, new Vector2Int(x, y))) * 16777619u);
            Assert.That(hash, Is.EqualTo(expected));
        }

        [Test]
        public void TheNames_AreInPolish()
        {
            Assert.That(LandMap.DisplayName(LandKind.OvergrownWalls), Is.EqualTo("Zarośnięte Mury"));
            Assert.That(LandMap.DisplayName(LandKind.MistyMarshes), Is.EqualTo("Mgliste Mokradła"));
            Assert.That(LandMap.DisplayName(LandKind.DeadForest), Is.EqualTo("Martwy Las"));
            Assert.That(LandMap.DisplayName(LandKind.HunterQuarter), Is.EqualTo("Dzielnica Łowców"));
            Assert.That(LandMap.DisplayName(LandKind.Popielisko), Is.EqualTo("Popielisko"));
            Assert.That(LandMap.DisplayName(LandKind.BladeMury), Is.EqualTo("Blade Mury"));
            Assert.That(LandMap.DisplayName(LandKind.Glebia), Is.EqualTo("Głębia"));
        }

        private static Vector2Int FindRegion(int seed, int row, LandKind land)
        {
            for (int x = 0; x < 200; x++)
            {
                foreach (int sign in new[] { 1, -1 })
                {
                    var region = new Vector2Int(x * sign, row);
                    if (LandMap.Of(seed, region) == land)
                    {
                        return region;
                    }
                }
            }

            Assert.Fail($"no {land} region in row {row}");
            return default;
        }
    }
}
