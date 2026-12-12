using System.Collections.Generic;
using LabyrinthOfEndless.UI;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.UI
{
    public sealed class DisplaySettingsTests
    {
        private static DisplayChoices Defaults() => new DisplayChoices
        {
            Resolution = new Vector2Int(1920, 1080),
            WindowMode = WindowModeChoice.FullscreenWindow,
            VSync = true,
            FpsCap = 0,
            RenderScalePercent = 100,
        };

        [Test]
        public void Settings_RoundTripThroughTheStore()
        {
            var store = new MemorySettingsStore();
            var chosen = new DisplayChoices
            {
                Resolution = new Vector2Int(1600, 900),
                WindowMode = WindowModeChoice.Windowed,
                VSync = false,
                FpsCap = 144,
                RenderScalePercent = 75,
            };

            DisplaySettings.Save(store, chosen);
            DisplayChoices loaded = DisplaySettings.Load(store, Defaults());

            Assert.That(loaded.Resolution, Is.EqualTo(chosen.Resolution));
            Assert.That(loaded.WindowMode, Is.EqualTo(chosen.WindowMode));
            Assert.That(loaded.VSync, Is.EqualTo(chosen.VSync));
            Assert.That(loaded.FpsCap, Is.EqualTo(chosen.FpsCap));
            Assert.That(loaded.RenderScalePercent, Is.EqualTo(chosen.RenderScalePercent));
        }

        [Test]
        public void FreshProfile_HasNothingSaved_AndLoadsTheDefaults()
        {
            var store = new MemorySettingsStore();
            Assert.That(DisplaySettings.HasSaved(store), Is.False);
            DisplayChoices loaded = DisplaySettings.Load(store, Defaults());
            Assert.That(loaded.Resolution, Is.EqualTo(new Vector2Int(1920, 1080)));
            Assert.That(loaded.VSync);
            DisplaySettings.Save(store, loaded);
            Assert.That(DisplaySettings.HasSaved(store));
        }

        [Test]
        public void LoadedValues_AreKeptInRange()
        {
            var store = new MemorySettingsStore();
            store.SetInt(DisplaySettings.RenderScaleKey, 10);
            store.SetInt(DisplaySettings.FpsCapKey, 130);
            store.SetInt(DisplaySettings.WindowModeKey, 9);
            store.SetInt(DisplaySettings.WidthKey, 0);
            DisplayChoices loaded = DisplaySettings.Load(store, Defaults());
            Assert.That(loaded.RenderScalePercent, Is.EqualTo(DisplaySettings.MinRenderScale));
            Assert.That(loaded.FpsCap, Is.EqualTo(120).Or.EqualTo(144));
            Assert.That((int)loaded.WindowMode, Is.InRange(0, 2));
            Assert.That(loaded.Resolution, Is.EqualTo(new Vector2Int(1920, 1080)));
        }

        [Test]
        public void MissingResolution_FallsBackToTheNearestOffered()
        {
            var offered = new List<Vector2Int> { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440) };
            Assert.That(DisplaySettings.ResolveResolution(new Vector2Int(1920, 1080), offered), Is.EqualTo(new Vector2Int(1920, 1080)));
            Assert.That(DisplaySettings.ResolveResolution(new Vector2Int(3840, 2160), offered), Is.EqualTo(new Vector2Int(2560, 1440)));
            Assert.That(DisplaySettings.ResolveResolution(new Vector2Int(1366, 768), offered), Is.EqualTo(new Vector2Int(1280, 720)));
            Assert.That(DisplaySettings.ResolveResolution(new Vector2Int(800, 600), new List<Vector2Int>()), Is.EqualTo(new Vector2Int(800, 600)));
        }

        [Test]
        public void Resolutions_AreDeduplicatedAndSorted()
        {
            var all = new[]
            {
                new Vector2Int(1920, 1080), new Vector2Int(1280, 720), new Vector2Int(1920, 1080),
                new Vector2Int(1920, 1080), new Vector2Int(1280, 1024), new Vector2Int(0, 0),
            };
            List<Vector2Int> unique = DisplaySettings.UniqueSizes(all);
            Assert.That(unique, Is.EqualTo(new[] { new Vector2Int(1280, 720), new Vector2Int(1280, 1024), new Vector2Int(1920, 1080) }));
        }

        [Test]
        public void WindowModes_MapBothWays()
        {
            foreach (WindowModeChoice mode in System.Enum.GetValues(typeof(WindowModeChoice)))
            {
                Assert.That(DisplaySettings.FromEngine(DisplaySettings.ToEngine(mode)), Is.EqualTo(mode));
            }
        }
    }
}
