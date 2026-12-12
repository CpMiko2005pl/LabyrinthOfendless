using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Landmarks;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// The landmarks of a region: always the same for the same region, different from region
    /// to region, standing where they may, and returned to the pools when a region is forgotten.
    /// </summary>
    public sealed class LandmarkTests
    {
        private const int WorldSeed = 1977;

        private static RegionData Region(int x, int y)
        {
            return RegionGenerator.Generate(WorldSeed, new Vector2Int(x, y), null);
        }

        private static string Describe(List<Landmark> landmarks)
        {
            var text = new System.Text.StringBuilder();
            foreach (Landmark landmark in landmarks)
            {
                text.Append(landmark.Kind).Append(landmark.Position).Append(landmark.Height.ToString("F3")).Append(landmark.Width.ToString("F3")).Append(landmark.Seed).Append(';');
            }

            return text.ToString();
        }

        [Test]
        public void Placement_IsDeterministic()
        {
            for (int y = 0; y < 3; y++)
            {
                string first = Describe(LandmarkPlanner.Plan(Region(1, y)));
                string second = Describe(LandmarkPlanner.Plan(Region(1, y)));
                Assert.That(second, Is.EqualTo(first), $"region 1,{y}");
            }
        }

        [Test]
        public void EveryRegion_HasItsOwnSet()
        {
            var seen = new HashSet<string>();
            var kinds = new HashSet<string>();
            for (int y = -1; y <= 4; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    List<Landmark> landmarks = LandmarkPlanner.Plan(Region(x, y));
                    Assert.That(seen.Add(Describe(landmarks)), Is.True, $"region {x},{y} repeats the landmarks of another region");

                    // Positions alone differ as well, not just the shapes.
                    var positions = new System.Text.StringBuilder();
                    foreach (Landmark landmark in landmarks)
                    {
                        positions.Append(landmark.Kind).Append(landmark.Position).Append(';');
                    }

                    Assert.That(kinds.Add(positions.ToString()), Is.True, $"region {x},{y} repeats the layout of another region");
                }
            }
        }

        [Test]
        public void Landmarks_StandWhereTheyMay()
        {
            for (int y = 0; y < 4; y++)
            {
                RegionData region = Region(0, y);
                List<Landmark> landmarks = LandmarkPlanner.Plan(region);
                float treeScale = LabyrinthOfEndless.Maze.Lands.LandProfiles.Of(region.Land).GreatTreeScale;
                float spacing = LandmarkPlanner.Spacing * (treeScale > 1f ? 0.65f : 1f);
                int towers = 0;
                int trees = 0;
                var loot = new HashSet<Vector2Int>(region.LootNodes);
                for (int i = 0; i < landmarks.Count; i++)
                {
                    Landmark landmark = landmarks[i];
                    Vector2Int tile = region.WorldToTile(region.RegionToWorld(landmark.Position));
                    if (landmark.IsTower)
                    {
                        towers++;
                        Assert.That(tile.x % 2 == 0 && tile.y % 2 == 0, Is.True, "a tower stands on a junction of walls");
                        Assert.That(region.IsFloorTile(tile.x, tile.y), Is.False, "a tower stands on wall, not on floor");
                        Assert.That(landmark.BaseHeight, Is.EqualTo(region.GetWallHeight(tile.x, tile.y)));
                        Assert.That(landmark.Height - landmark.BaseHeight, Is.InRange(LandmarkPlanner.MinTowerRise, LandmarkPlanner.MaxTowerRise));
                        Assert.That(landmark.Height, Is.GreaterThan(22f), "a tower shows above the boundary walls");
                    }
                    else
                    {
                        trees++;
                        var node = new Vector2Int(tile.x >> 1, tile.y >> 1);
                        Assert.That(region.IsDeadEnd(node.x, node.y), Is.True, "a great tree fills a dead end");
                        Assert.That(loot.Contains(node), Is.False, "a great tree leaves the loot alone");
                        Assert.That(region.GetChamberIndex(node.x, node.y), Is.LessThan(0));
                        Assert.That(landmark.Position, Is.EqualTo(region.GetNodeCenter(node)));
                        Assert.That(landmark.Height, Is.InRange(LandmarkPlanner.MinTreeHeight, LandmarkPlanner.MaxTreeHeight));
                    }

                    for (int j = 0; j < i; j++)
                    {
                        Assert.That(Vector3.Distance(landmark.Position, landmarks[j].Position), Is.GreaterThanOrEqualTo(spacing * 0.5f - 0.01f), "landmarks keep apart");
                    }
                }

                Assert.That(towers, Is.InRange(LandmarkPlanner.MinTowers, LandmarkPlanner.MaxTowers), $"towers of region 0,{y}");
                // A forest land wants more of them; a region may have too few free dead ends for all.
                int most = Mathf.RoundToInt(LandmarkPlanner.MaxTrees * treeScale);
                Assert.That(trees, Is.InRange(LandmarkPlanner.MinTrees, most), $"great trees of region 0,{y}");
            }
        }

        [Test]
        public void Towers_AreCheapAndClosed()
        {
            var builder = new TowerMeshBuilder();
            var mesh = new Mesh();
            try
            {
                foreach (LandmarkKind kind in new[] { LandmarkKind.Tower, LandmarkKind.BrokenTower })
                {
                    var tower = new Landmark(kind, new Vector3(60f, 0f, 120f), 9f, 28f, 3.2f, 0xC0FFEEu);
                    builder.BuildInto(mesh, tower, WorldSeed, new Vector3(444f, 0f, 504f));
                    Assert.That(builder.TriangleCount, Is.InRange(40, 400), kind.ToString());
                    Assert.That(mesh.bounds.min.y, Is.EqualTo(0f).Within(0.001f));
                    Assert.That(mesh.bounds.max.y, Is.EqualTo(28f).Within(0.001f), "the top is where the plan says");
                    Assert.That(mesh.bounds.extents.x, Is.LessThan(2.3f));
                    Assert.That(mesh.colors32.Length, Is.EqualTo(mesh.vertexCount), "vertex colours for the wall material");

                    // The same tower again gives the same mesh.
                    Vector3[] first = mesh.vertices;
                    builder.BuildInto(mesh, tower, WorldSeed, new Vector3(444f, 0f, 504f));
                    Assert.That(mesh.vertices, Is.EqualTo(first));
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void ForgottenRegions_ReturnTheirLandmarksToThePools()
        {
            var parent = new GameObject("Landmark Test");
            var system = new LandmarkSystem(parent.transform, null, null);
            try
            {
                RegionData home = Region(0, 0);
                RegionData north = Region(0, 1);
                List<Landmark> homeLandmarks = LandmarkPlanner.Plan(home);
                List<Landmark> northLandmarks = LandmarkPlanner.Plan(north);

                system.Add(home, homeLandmarks, Vector3.zero);
                system.Add(north, northLandmarks, new Vector3(0f, 0f, 384f));
                Assert.That(system.PendingCount, Is.EqualTo(homeLandmarks.Count + northLandmarks.Count));
                system.Update();
                Assert.That(system.ActiveCount, Is.EqualTo(1), "one landmark per frame");
                system.BuildNow();
                Assert.That(system.ActiveCount, Is.EqualTo(homeLandmarks.Count + northLandmarks.Count));
                Assert.That(system.PendingCount, Is.Zero);
                Assert.That(system.Triangles, Is.GreaterThan(0));

                var positions = new List<Vector3>();
                system.GetPositions(new Vector2Int(0, 1), positions);
                Assert.That(positions.Count, Is.EqualTo(northLandmarks.Count));
                Assert.That(positions[0], Is.EqualTo(northLandmarks[0].Position + new Vector3(0f, 0f, 384f)));

                // The origin moves one region north.
                system.Shift(new Vector3(0f, 0f, -384f));
                system.GetPositions(new Vector2Int(0, 1), positions);
                Assert.That(positions[0], Is.EqualTo(northLandmarks[0].Position));

                int created = system.CreatedCount;
                system.Remove(Vector2Int.zero);
                system.Remove(new Vector2Int(0, 1));
                Assert.That(system.ActiveCount, Is.Zero);
                Assert.That(system.Triangles, Is.Zero);
                Assert.That(system.RegionCount, Is.Zero);
                Assert.That(system.PooledCount, Is.EqualTo(created), "every landmark is back in a pool");
                Assert.That(parent.GetComponentsInChildren<Collider>(false), Is.Empty, "nothing solid is left behind");
                Assert.That(parent.GetComponentsInChildren<Renderer>(false), Is.Empty, "nothing visible is left behind");

                // The same regions again are served from the pools.
                system.Add(home, homeLandmarks, Vector3.zero);
                system.Add(north, northLandmarks, new Vector3(0f, 0f, 384f));
                system.BuildNow();
                Assert.That(system.CreatedCount, Is.EqualTo(created));
                Assert.That(system.PooledCount, Is.Zero);
            }
            finally
            {
                system.Dispose();
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void FarWalls_StandInOnlyForFragmentsThatAreNotLoaded()
        {
            var parent = new GameObject("Far Wall Test");
            var system = new FarWallSystem(parent.transform, null);
            try
            {
                RegionData home = Region(0, 0);
                var coordinates = Vector2Int.zero;
                system.Add(home, Vector3.zero);
                Assert.That(system.VisibleCount, Is.EqualTo(home.FragmentsX + home.FragmentsY));

                MeshFilter south = parent.transform.Find("Far Walls/Far Walls 0,0/Far Wall South").GetComponent<MeshFilter>();
                Assert.That(south.sharedMesh.triangles.Length / 3, Is.EqualTo(10), "ten triangles a stretch");
                Assert.That(south.sharedMesh.bounds.size, Is.EqualTo(new Vector3(48f, home.GetWallHeight(1, 0), 2f)));

                // The corner fragment holds a stretch of both walls; one in the middle holds neither.
                system.SetLoaded(coordinates, new Vector2Int(0, 0), true);
                Assert.That(system.IsShown(coordinates, true, 0), Is.False);
                Assert.That(system.IsShown(coordinates, false, 0), Is.False);
                system.SetLoaded(coordinates, new Vector2Int(3, 0), true);
                Assert.That(system.IsShown(coordinates, true, 3), Is.False);
                Assert.That(system.IsShown(coordinates, false, 3), Is.True);
                system.SetLoaded(coordinates, new Vector2Int(3, 3), true);
                Assert.That(system.VisibleCount, Is.EqualTo(home.FragmentsX + home.FragmentsY - 3));

                system.SetLoaded(coordinates, new Vector2Int(3, 0), false);
                Assert.That(system.IsShown(coordinates, true, 3), Is.True, "the stand-in is back when the fragment goes");

                int created = system.CreatedCount;
                system.Remove(coordinates);
                Assert.That(system.VisibleCount, Is.Zero);
                Assert.That(system.PooledCount, Is.EqualTo(created));
                Assert.That(parent.GetComponentsInChildren<Renderer>(false), Is.Empty);

                system.Add(Region(0, 1), new Vector3(0f, 0f, 384f));
                Assert.That(system.CreatedCount, Is.EqualTo(created), "served from the pool");
                Assert.That(system.VisibleCount, Is.EqualTo(created));
            }
            finally
            {
                system.Dispose();
                Object.DestroyImmediate(parent);
            }
        }
    }
}
