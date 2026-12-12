using System;
using System.IO;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Map;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Map
{
    public sealed class SketchMapTests
    {
        private GameObject _host;
        private Sketchbook _book;
        private RegionData _home;
        private RegionData _next;

        [OneTimeSetUp]
        public void Generate()
        {
            _home = RegionGenerator.Generate(2671);
            _next = RegionGenerator.Generate(2671, Vector2Int.up);
        }

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("Sketch test");
            _book = _host.AddComponent<Sketchbook>();
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_host);

        private void Step(RegionData region, Vector2Int node) =>
            _book.Observe(region, region.RegionToWorld(region.GetNodeCenter(node)));

        [Test]
        public void RetracingAnEdgeKeepsOneLinkAndOneChamber()
        {
            Step(_home, _home.MainRoute[0]);
            Step(_home, _home.MainRoute[1]);
            Step(_home, _home.MainRoute[0]);
            var page = _book.Pages[0];
            Assert.AreEqual(2, page.visits.Count);
            Assert.AreEqual(1, page.links.Count);
            Assert.AreEqual(1, page.chambers.Count);
            Assert.AreEqual(1, page.marks.FindAll(mark => mark.z == 1).Count);
        }

        [Test]
        public void GatesKeepEightPagesWithoutJoiningRegions()
        {
            for (int i = 0; i < 10; i++)
            {
                RegionData r = i % 2 == 0 ? _home : _next;
                Step(r, r.StartNode);
            }
            Assert.AreEqual(8, _book.Pages.Count);
            Assert.AreEqual(_home.Coordinates, _book.Pages[0].region);
            Assert.AreEqual(_next.Coordinates, _book.Pages[7].region);
            Assert.IsEmpty(_book.Pages[7].links);
        }

        [Test]
        public void OriginShiftPreservesThePageAndTheNextEdge()
        {
            Step(_home, _home.MainRoute[0]);
            var page = _book.Pages[0];
            var before = page.visits[0];
            int revision = _book.Revision;
            Vector3 offset = new(384, 0, -384);
            WorldEvents.RaiseOriginShifted(offset);
            _book.Observe(_home, _home.GetNodeCenter(before) + offset);
            Assert.AreEqual(revision, _book.Revision);
            WorldEvents.RaiseOriginShifted(-offset);
            Step(_home, _home.MainRoute[1]);
            Assert.AreSame(page, _book.Pages[0]);
            Assert.AreEqual(before, page.visits[0]);
            Assert.AreEqual(1, page.links.Count);
        }

        [Test]
        public void RestoredPageWaitsForPlacementAndResumesWithoutAnInventedLink()
        {
            Step(_next, _next.MainRoute[0]);
            var saved = _book.Pages[0];
            _book.Restore(new() { saved });
            Step(_home, _home.StartNode);
            Step(_next, _next.MainRoute[1]);
            Assert.AreEqual(1, _book.Pages.Count);
            Assert.AreSame(saved, _book.Pages[0]);
            Assert.IsEmpty(saved.links);
            Step(_next, _next.MainRoute[2]);
            Assert.AreEqual(1, saved.links.Count);
        }

        [Test]
        public void CheckpointRoundTripKeepsOnlyMatchingSeed()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
            try
            {
                Step(_home, _home.MainRoute[0]);
                var archive = new SketchArchive { seed = _home.WorldSeed, pages = _book.Pages };
                archive.Write(path);
                Step(_home, _home.MainRoute[1]);
                archive.Write(path);
                Assert.IsNull(SketchArchive.Read(path, _home.WorldSeed + 1));
                var page = SketchArchive.Read(path, _home.WorldSeed).pages[0];
                Assert.AreEqual(_book.Pages[0].chambers, page.chambers);
                Assert.AreEqual(_book.Pages[0].lastLink, page.lastLink);
                Assert.AreEqual(_book.Pages[0].visits, page.visits);
                Assert.AreEqual(_book.Pages[0].links, page.links);
                Assert.AreEqual(_book.Pages[0].marks, page.marks);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".tmp");
            }
        }

        [Test]
        public void RestoredSketchDrawsEverySavedLinkInsideThePage()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
            var sheet = new GameObject("Sketch sheet test");
            try
            {
                for (int i = 0; i < 12; i++) Step(_home, _home.MainRoute[i]);
                // A hideout far from the route widens the frame, as a rest does in the game.
                Step(_home, _home.MainRoute[_home.MainRoute.Count - 1]);
                int saved = _book.Pages[0].links.Count;
                Assert.Greater(saved, 5);
                new SketchArchive { seed = _home.WorldSeed, pages = _book.Pages }.Write(path);

                _book.Restore(SketchArchive.Read(path, _home.WorldSeed).pages);
                var restored = _book.Pages[_book.Pages.Count - 1];
                var drawing = sheet.AddComponent<SketchDrawing>();
                drawing.Draw(restored);

                Assert.AreEqual(saved, restored.links.Count);
                CollectionAssert.AreEquivalent(restored.links, drawing.DrawnLinks);
                int columns = restored.columns;
                foreach (var link in restored.links)
                {
                    foreach (int index in new[] { link.x, link.y })
                    {
                        Vector2 at = drawing.ToSheet(new Vector2(index % columns, index / columns));
                        Assert.That(at.x, Is.InRange(-0.5f, 0.5f), "link end is outside the page width");
                        Assert.That(at.y, Is.InRange(-0.315f, 0.315f), "link end is outside the page height");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sheet);
                File.Delete(path);
                File.Delete(path + ".tmp");
            }
        }
    }
}
