using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// The build march reads its request from the command line. Parsing must never break
    /// a normal start: anything but a flag with two parseable numbers is no request at
    /// all, and numbers outside the sane range are clamped, not trusted.
    /// </summary>
    public sealed class MarchRequestTests
    {
        [Test]
        public void NoArguments_NoRequest()
        {
            Assert.That(MarchRequest.TryParse(new[] { "LabyrinthOfEndless.exe" }, out MarchRequest request), Is.False);
            Assert.That(request, Is.Null);
            Assert.That(MarchRequest.TryParse(null, out request), Is.False);
            Assert.That(request, Is.Null);
            Assert.That(MarchRequest.TryParse(new string[0], out request), Is.False);
        }

        [Test]
        public void FlagWithValues_Parses()
        {
            Assert.That(
                MarchRequest.TryParse(
                    new[] { "LabyrinthOfEndless.exe", "-screen-width", "960", "-labyrinth-march", "18", "12" },
                    out MarchRequest request),
                Is.True);
            Assert.That(request.Regions, Is.EqualTo(18));
            Assert.That(request.Speed, Is.EqualTo(12f));
        }

        [Test]
        public void FlagWithoutBothValues_NoRequest()
        {
            Assert.That(MarchRequest.TryParse(new[] { "exe", "-labyrinth-march" }, out MarchRequest request), Is.False);
            Assert.That(request, Is.Null);
            Assert.That(MarchRequest.TryParse(new[] { "exe", "-labyrinth-march", "2" }, out request), Is.False);
            Assert.That(request, Is.Null);
        }

        [Test]
        public void NonNumericValues_NoRequest()
        {
            Assert.That(MarchRequest.TryParse(new[] { "exe", "-labyrinth-march", "deep", "12" }, out MarchRequest request), Is.False);
            Assert.That(MarchRequest.TryParse(new[] { "exe", "-labyrinth-march", "18", "fast" }, out request), Is.False);
            Assert.That(MarchRequest.TryParse(new[] { "exe", "-labyrinth-march", "18", "NaN" }, out request), Is.False);
            Assert.That(MarchRequest.TryParse(new[] { "exe", "-labyrinth-march", "18", "Infinity" }, out request), Is.False);
            Assert.That(MarchRequest.TryParse(new[] { "exe", "-labyrinth-march", "99999999999999999999", "12" }, out request), Is.False);
            Assert.That(request, Is.Null);
        }

        [Test]
        public void DecimalSpeed_ParsesWithDot()
        {
            Assert.That(MarchRequest.TryParse(new[] { "exe", "-labyrinth-march", "2", "6.5" }, out MarchRequest request), Is.True);
            Assert.That(request.Speed, Is.EqualTo(6.5f));
        }

        [Test]
        public void NumbersOutsideRange_AreClamped()
        {
            Assert.That(MarchRequest.TryParse(new[] { "exe", "-labyrinth-march", "0", "0" }, out MarchRequest request), Is.True);
            Assert.That(request.Regions, Is.EqualTo(MarchRequest.MinRegions));
            Assert.That(request.Speed, Is.EqualTo(MarchRequest.MinSpeed));

            Assert.That(MarchRequest.TryParse(new[] { "exe", "-labyrinth-march", "-3", "-2" }, out request), Is.True);
            Assert.That(request.Regions, Is.EqualTo(MarchRequest.MinRegions));
            Assert.That(request.Speed, Is.EqualTo(MarchRequest.MinSpeed));

            Assert.That(MarchRequest.TryParse(new[] { "exe", "-labyrinth-march", "500", "900" }, out request), Is.True);
            Assert.That(request.Regions, Is.EqualTo(MarchRequest.MaxRegions));
            Assert.That(request.Speed, Is.EqualTo(MarchRequest.MaxSpeed));
        }

        [Test]
        public void Constructor_ClampsAndRejectsNaN()
        {
            var absurd = new MarchRequest(1000, 1000f);
            Assert.That(absurd.Regions, Is.EqualTo(MarchRequest.MaxRegions));
            Assert.That(absurd.Speed, Is.EqualTo(MarchRequest.MaxSpeed));

            var nan = new MarchRequest(1, float.NaN);
            Assert.That(nan.Speed, Is.EqualTo(MarchRequest.DefaultSpeed));
        }

        [Test]
        public void Default_IsTheShortEditorMarch()
        {
            Assert.That(MarchRequest.DefaultRegions, Is.EqualTo(2));
            Assert.That(MarchRequest.DefaultSpeed, Is.EqualTo(6f));
            Assert.That(MarchRequest.Default.Regions, Is.EqualTo(2));
            Assert.That(MarchRequest.Default.Speed, Is.EqualTo(6f));
        }

        [Test]
        public void ReportDirectory_EditorKeepsProjectLogs()
        {
            string dataPath = Path.Combine(Path.GetTempPath(), "Game", "Assets");
            string profile = Path.Combine(Path.GetTempPath(), "Profile");
            string expected = Path.Combine(Path.GetTempPath(), "Game", "Logs");
            Assert.That(MarchRequest.ReportDirectory(true, dataPath, profile), Is.EqualTo(expected));
        }

        [Test]
        public void ReportDirectory_PlayerUsesProfileFolder()
        {
            string dataPath = Path.Combine(Path.GetTempPath(), "Builds", "Windows", "LabyrinthOfEndless_Data");
            string profile = Path.Combine(Path.GetTempPath(), "CpMiko2005pl", "LabyrinthOfendless");
            Assert.That(MarchRequest.ReportDirectory(false, dataPath, profile), Is.EqualTo(profile));
            Assert.That(
                Path.Combine(MarchRequest.ReportDirectory(false, dataPath, profile), MarchRequest.ReportFileName),
                Is.EqualTo(Path.Combine(profile, "world-march-last.txt")));
        }

        [Test]
        public void ReportDirectory_EditorWithoutDataPath_FallsBackToProfile()
        {
            string profile = Path.Combine(Path.GetTempPath(), "Profile");
            Assert.That(MarchRequest.ReportDirectory(true, null, profile), Is.EqualTo(profile));
            Assert.That(MarchRequest.ReportDirectory(true, string.Empty, profile), Is.EqualTo(profile));
        }

        [Test]
        public void HidingForMarch_TracksEveryEnemyOnce_AndRestoresThemAll()
        {
            var tracked = new List<GameObject>();
            var atStart = new GameObject("EnemyAtStart");
            var spawnedLater = new GameObject("EnemySpawnedLater");
            var alreadyOff = new GameObject("EnemyAlreadyOff");
            alreadyOff.SetActive(false);
            try
            {
                Assert.That(WorldMarch.HideEnemyForMarch(atStart, tracked), Is.True);
                Assert.That(atStart.activeSelf, Is.False);
                Assert.That(WorldMarch.HideEnemyForMarch(atStart, tracked), Is.False, "not tracked twice");
                Assert.That(WorldMarch.HideEnemyForMarch(spawnedLater, tracked), Is.True,
                    "an enemy spawned during the march is hidden too, not only those present at the start");
                Assert.That(WorldMarch.HideEnemyForMarch(alreadyOff, tracked), Is.False,
                    "one that was already off is not ours to switch back on");
                Assert.That(WorldMarch.HideEnemyForMarch(null, tracked), Is.False);
                Assert.That(tracked.Count, Is.EqualTo(2));

                WorldMarch.RestoreEnemiesAfterMarch(tracked);

                Assert.That(atStart.activeSelf, Is.True);
                Assert.That(spawnedLater.activeSelf, Is.True);
                Assert.That(alreadyOff.activeSelf, Is.False);
                Assert.That(tracked, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(atStart);
                Object.DestroyImmediate(spawnedLater);
                Object.DestroyImmediate(alreadyOff);
            }
        }

        [Test]
        public void BootstrapStart_OutsidePlayMode_StartsNothing()
        {
            Assert.That(MarchBootstrap.Start(null), Is.False);
            Assert.That(MarchBootstrap.Start(MarchRequest.Default), Is.False);
            Assert.That(MarchBootstrap.Active, Is.Null);
        }

        [TearDown]
        public void TearDown()
        {
            // No test may leave a march request behind for the menu of a later Play session.
            MarchRequest.Current = null;
        }
    }
}
