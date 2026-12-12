using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// Checks the hideouts: roofed dead ends with one doorway, a few per region and apart.
    /// </summary>
    public sealed class HideoutTests
    {
        private const float Tolerance = 0.001f;
        private static readonly int[] s_seeds = { 1977, 42, 7 };

        [Test]
        public void Hideouts_AreSpacedDeadEndsWithoutEnemiesOrLoot([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = RegionGenerator.Generate(seed);
            Assert.That(region.Hideouts.Count, Is.InRange(1, 4), "a region has a few hideouts");

            for (int i = 0; i < region.Hideouts.Count; i++)
            {
                Vector2Int node = region.Hideouts[i];
                Assert.That(region.IsHideout(node.x, node.y), Is.True);
                Assert.That(region.IsDeadEnd(node.x, node.y), Is.True, "a hideout has one way in");
                Assert.That(region.GetChamberIndex(node.x, node.y), Is.EqualTo(-1));
                Assert.That(region.EnemySpawnNodes, Has.No.Member(node), "no enemy starts in a hideout");
                Assert.That(region.LootNodes, Has.No.Member(node), "loot dead ends are elsewhere");
                Assert.That(region.IsOpen(node, region.GetHideoutDoor(node.x, node.y)), Is.True, "the door is on the open side");

                for (int j = 0; j < i; j++)
                {
                    float distance = Vector2Int.Distance(node, region.Hideouts[j]) * MazeMetrics.NodePitch;
                    Assert.That(distance, Is.GreaterThanOrEqualTo(110f - MazeMetrics.NodePitch), "hideouts lie apart");
                }

                int roomX = MazeMetrics.NodeToTile(node.x);
                int roomY = MazeMetrics.NodeToTile(node.y);
                Assert.That(region.IsHideoutRoomTile(roomX, roomY), Is.True);
                Assert.That(region.GetSkyOpenness(roomX, roomY), Is.LessThan(0.2f), "the room is roofed, so it sees no sky");

                MazeDirection door = region.GetHideoutDoor(node.x, node.y);
                int doorX = roomX + MazeDirections.Dx(door);
                int doorY = roomY + MazeDirections.Dy(door);
                Assert.That(region.HideoutOfDoorTile(doorX, doorY, out Vector2Int owner), Is.True, "the edge on the open side is the doorway");
                Assert.That(owner, Is.EqualTo(node));
            }
        }

        [Test]
        public void Doorway_LeavesAClearOpeningAndTheRoomHasARoof([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = RegionGenerator.Generate(seed);
            var builder = new FragmentMeshBuilder(region);
            var meshes = new List<Mesh>();
            try
            {
                foreach (Vector2Int node in region.Hideouts)
                {
                    MazeDirection door = region.GetHideoutDoor(node.x, node.y);
                    int roomX = MazeMetrics.NodeToTile(node.x);
                    int roomY = MazeMetrics.NodeToTile(node.y);

                    // The room and its doorway may lie in two fragments.
                    var triangles = new List<(Vector3 centre, Vector3 normal)>();
                    CollectTriangles(region, builder, meshes, FragmentOfTile(region, roomX, roomY), triangles);
                    Vector2Int doorFragment = FragmentOfTile(region, roomX + MazeDirections.Dx(door), roomY + MazeDirections.Dy(door));
                    if (doorFragment != FragmentOfTile(region, roomX, roomY))
                    {
                        CollectTriangles(region, builder, meshes, doorFragment, triangles);
                    }

                    Vector3 outward = MazeDirections.ToVector3(door);
                    Vector3 room = region.GetNodeCenter(node);
                    Vector3 doorCentre = room + outward * ((MazeMetrics.CellSize + MazeMetrics.WallThickness) * 0.5f);
                    Vector3 across = new Vector3(Mathf.Abs(outward.z), 0f, Mathf.Abs(outward.x));
                    float halfWidth = FragmentMeshBuilder.HideoutDoorWidth * 0.5f - 0.05f;

                    int roof = 0;
                    int jambs = 0;
                    foreach ((Vector3 centre, Vector3 normal) in triangles)
                    {
                        Vector3 local = centre - doorCentre;
                        float side = Vector3.Dot(local, across);
                        float depth = Vector3.Dot(local, outward);
                        bool inDoorway = Mathf.Abs(side) < halfWidth && Mathf.Abs(depth) < MazeMetrics.WallThickness * 0.5f - 0.05f;
                        if (inDoorway)
                        {
                            Assert.That(centre.y, Is.GreaterThanOrEqualTo(FragmentMeshBuilder.HideoutDoorHeight - Tolerance), "nothing stands in the doorway");
                        }

                        if (Mathf.Abs(side) > halfWidth && Mathf.Abs(side) < MazeMetrics.CellSize * 0.5f && Mathf.Abs(depth) < Tolerance + MazeMetrics.WallThickness * 0.5f
                            && centre.y < FragmentMeshBuilder.HideoutDoorHeight)
                        {
                            jambs++;
                        }

                        Vector3 fromRoom = centre - room;
                        if (Mathf.Abs(fromRoom.x) < MazeMetrics.CellSize * 0.5f && Mathf.Abs(fromRoom.z) < MazeMetrics.CellSize * 0.5f
                            && normal.y < -0.5f && Mathf.Abs(centre.y - FragmentMeshBuilder.HideoutRoofHeight) < Tolerance)
                        {
                            roof++;
                        }
                    }

                    Assert.That(jambs, Is.GreaterThan(0), $"hideout {node}: the doorway has jambs");
                    Assert.That(roof, Is.GreaterThan(0), $"hideout {node}: the room has a ceiling");
                }
            }
            finally
            {
                foreach (Mesh mesh in meshes)
                {
                    Object.DestroyImmediate(mesh);
                }
            }
        }

        private static Vector2Int FragmentOfTile(RegionData region, int tx, int ty)
        {
            for (int fy = 0; fy < region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < region.FragmentsX; fx++)
                {
                    if (region.GetFragmentTileRange(fx, fy).Contains(new Vector2Int(tx, ty)))
                    {
                        return new Vector2Int(fx, fy);
                    }
                }
            }

            Assert.Fail($"tile {tx},{ty} lies in no fragment");
            return default;
        }

        // The centre (in region space) and the normal of every triangle of the walls of a fragment.
        private static void CollectTriangles(RegionData region, FragmentMeshBuilder builder, List<Mesh> meshes, Vector2Int fragment,
            List<(Vector3 centre, Vector3 normal)> triangles)
        {
            Mesh walls = builder.BuildWalls(fragment.x, fragment.y);
            meshes.Add(walls);
            Vector3 origin = region.GetFragmentOrigin(fragment.x, fragment.y);
            Vector3[] positions = walls.vertices;
            Vector3[] normals = walls.normals;
            int[] indices = walls.triangles;
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 centre = (positions[indices[i]] + positions[indices[i + 1]] + positions[indices[i + 2]]) / 3f + origin;
                triangles.Add((centre, normals[indices[i]]));
            }
        }
    }
}
