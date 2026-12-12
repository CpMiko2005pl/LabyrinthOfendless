using System;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.UI;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.UI
{
    public sealed class DailyMazeTests
    {
        private const int TestSeed = -987654;
        private const string TestKey = "DailyMaze.Best.-987654";

        [TearDown]
        public void Clear()
        {
            RunMode.Reset();
            PlayerPrefs.DeleteKey(TestKey);
        }

        [Test]
        public void EveryoneChangesMazeAtTheSameUtcMidnight()
        {
            var midnight = new DateTimeOffset(2028, 3, 1, 0, 0, 0, TimeSpan.Zero);
            Assert.AreEqual(20280229, DailyMaze.Seed(midnight.AddTicks(-1)));
            Assert.AreEqual(20280301, DailyMaze.Seed(midnight.ToOffset(TimeSpan.FromHours(-8))));
            Assert.AreEqual(20280301, DailyMaze.Seed(midnight.AddHours(23).ToOffset(TimeSpan.FromHours(9))));
        }

        [Test]
        public void SwitchingModesClearsPreviousFlags()
        {
            RunMode.StartDaily(TestSeed);
            Assert.IsTrue(RunMode.IsDaily);
            Assert.IsFalse(RunMode.IsWalk);
            RunMode.StartWalk();
            Assert.IsNull(RunMode.DailySeed);
            Assert.IsTrue(RunMode.IsWalk);
            RunMode.Reset();
            Assert.IsFalse(RunMode.IsWalk);
            Assert.IsFalse(RunMode.IsDaily);
        }

        [Test]
        public void BestWholeMetreSurvivesRetriesAndIgnoresOtherModes()
        {
            RunMode.StartDaily(TestSeed);
            DailyMaze.Record(52.9f);
            RunMode.StartDaily(TestSeed);
            DailyMaze.Record(10);
            RunMode.StartWalk();
            DailyMaze.Record(90);
            RunMode.Reset();
            DailyMaze.Record(120);
            Assert.AreEqual(52, DailyMaze.Best(TestSeed));
        }
    }
}
