using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// Checks the soil weight the ground mesh carries in uv1.x: the paving turns to earth
    /// where the vegetation plants grass and nowhere in the middle of a corridor.
    /// </summary>
    public sealed class GroundSoilTests
    {
        private const int Seed = 1977;

        private RegionData _region;
        private readonly Dictionary<long, float> _soil = new Dictionary<long, float>();
        private readonly Dictionary<long, Color32> _colors = new Dictionary<long, Color32>();

        [OneTimeSetUp]
        public void BuildGround()
        {
            _region = RegionGenerator.Generate(Seed);
            var builder = new FragmentMeshBuilder(_region);
            var uv = new List<Vector2>();
            var extra = new List<Vector2>();
            for (int fy = 0; fy < _region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < _region.FragmentsX; fx++)
                {
                    Mesh mesh = builder.BuildGround(fx, fy);
                    mesh.GetUVs(0, uv);
                    mesh.GetUVs(1, extra);
                    Color32[] colors = mesh.colors32;
                    Vector3[] positions = mesh.vertices;
                    Assert.That(extra.Count, Is.EqualTo(mesh.vertexCount), "every ground vertex carries uv1");
                    for (int i = 0; i < uv.Count; i++)
                    {
                        Assert.That(extra[i].x, Is.InRange(0f, 1f));

                        // Only the flat floor on the 2 m lattice; the basin of a cistern has no soil.
                        if (Mathf.Abs(positions[i].y) > 0.001f || !OnLattice(uv[i]))
                        {
                            Assert.That(extra[i].x, Is.Zero, "no soil off the flat floor");
                            continue;
                        }

                        long key = Key(uv[i].x, uv[i].y);
                        if (_soil.TryGetValue(key, out float known))
                        {
                            Assert.That(extra[i].x, Is.EqualTo(known), $"tiles and fragments agree on the soil at {uv[i]}");
                        }

                        _soil[key] = extra[i].x;
                        _colors[key] = colors[i];
                    }

                    Object.DestroyImmediate(mesh);
                }
            }
        }

        [Test]
        public void Soil_LiesUnderTheGrassOfChambers()
        {
            var planner = new VegetationPlanner(_region);
            var plan = new FragmentVegetationPlan();
            int garden = 0;
            int elsewhere = 0;
            int bare = 0;
            float thinnestGarden = 1f;
            for (int fy = 0; fy < _region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < _region.FragmentsX; fx++)
                {
                    planner.Plan(fx, fy, plan);
                    foreach (GroundPlant tuft in plan.GrassTufts)
                    {
                        if (tuft.ChamberIndex < 0)
                        {
                            continue;
                        }

                        float soil = SoilAt(tuft.Position.x, tuft.Position.z);
                        if (_region.Chambers[tuft.ChamberIndex].Kind == ChamberKind.Garden)
                        {
                            garden++;
                            thinnestGarden = Mathf.Min(thinnestGarden, soil);
                        }
                        else
                        {
                            elsewhere++;
                            bare += soil > 0.02f ? 0 : 1;
                        }
                    }
                }
            }

            Debug.Log($"[GroundSoilTests] garden tufts {garden}, thinnest soil under one {thinnestGarden:F2}; tufts in other chambers {elsewhere}, on bare paving {bare}");
            Assert.That(garden, Is.GreaterThan(1000));
            Assert.That(elsewhere, Is.GreaterThan(1000));
            Assert.That(thinnestGarden, Is.GreaterThan(0.2f), "every tuft of a garden stands on soil");
            Assert.That(bare, Is.LessThanOrEqualTo(elsewhere / 50), "the grass of the other chambers stands on its patch of soil");
        }

        [Test]
        public void Soil_IsAbsentFromCorridorCentresAndGateways()
        {
            int centres = 0;
            int wallFeet = 0;
            int wallFeetWithSoil = 0;
            foreach (KeyValuePair<long, float> entry in _soil)
            {
                Color32 color = _colors[entry.Key];
                if (color.g != 0)
                {
                    continue;
                }

                if (color.a == 255)
                {
                    centres++;
                    Assert.That(entry.Value, Is.Zero, "the paved middle of a corridor has no soil");
                }
                else
                {
                    wallFeet++;
                    wallFeetWithSoil += entry.Value > 0f ? 1 : 0;
                    Assert.That(entry.Value, Is.LessThanOrEqualTo(VegetationField.CorridorSoil + 0.001f), "a corridor only gets a thin strip at the wall foot");
                }
            }

            Assert.That(centres, Is.GreaterThan(1000));
            Assert.That(wallFeetWithSoil, Is.InRange(wallFeet / 50, wallFeet * 3 / 4), "some wall feet of the corridors carry soil, most of their length does not");

            foreach (MazeDirection side in new[] { MazeDirection.South, MazeDirection.West })
            {
                Vector2Int tile = _region.GetGateTile(side);
                for (float x = MazeMetrics.TileMin(tile.x); x <= MazeMetrics.TileMax(tile.x); x += 2f)
                {
                    for (float z = MazeMetrics.TileMin(tile.y); z <= MazeMetrics.TileMax(tile.y); z += 2f)
                    {
                        Assert.That(_soil[Key(x, z)], Is.Zero, "a gateway is paved");
                    }
                }
            }
        }

        [Test]
        public void Soil_SeparatesGardensFromPavedChambers()
        {
            // Mean soil over the open floor of each kind of chamber: a garden is mostly earth,
            // a camp or a courtyard mostly paving.
            var sum = new Dictionary<ChamberKind, float>();
            var count = new Dictionary<ChamberKind, int>();
            foreach (KeyValuePair<long, float> entry in _soil)
            {
                Color32 color = _colors[entry.Key];
                if (color.g != 255 || color.a != 255)
                {
                    continue;
                }

                float x = (int)(entry.Key >> 32);
                float z = (int)(entry.Key & 0xFFFFFFFF);
                int chamber = _region.GetChamberIndexAtTile(MazeMetrics.WorldToTile(x + 0.1f), MazeMetrics.WorldToTile(z + 0.1f));
                if (chamber < 0)
                {
                    continue;
                }

                ChamberKind kind = _region.Chambers[chamber].Kind;
                sum.TryGetValue(kind, out float s);
                count.TryGetValue(kind, out int n);
                sum[kind] = s + entry.Value;
                count[kind] = n + 1;
            }

            float gardens = sum[ChamberKind.Garden] / count[ChamberKind.Garden];
            float courtyards = sum[ChamberKind.Courtyard] / count[ChamberKind.Courtyard];
            float camps = sum[ChamberKind.Camp] / count[ChamberKind.Camp];
            Debug.Log($"[GroundSoilTests] mean soil: gardens {gardens:F2}, courtyards {courtyards:F2}, camps {camps:F2}");
            Assert.That(gardens, Is.GreaterThan(0.7f));
            Assert.That(courtyards, Is.InRange(0.02f, 0.5f));
            Assert.That(camps, Is.LessThan(courtyards));
        }

        [Test]
        public void Soil_IsTheSameEveryBuild()
        {
            var first = new FragmentMeshBuilder(RegionGenerator.Generate(Seed));
            var second = new FragmentMeshBuilder(RegionGenerator.Generate(Seed));
            var a = new List<Vector2>();
            var b = new List<Vector2>();
            foreach ((int fx, int fy) in new[] { (2, 0), (3, 0), (1, 1), (5, 6) })
            {
                // The second builder fills another fragment first: nothing may carry over.
                Object.DestroyImmediate(second.BuildGround(0, 7));
                Mesh meshA = first.BuildGround(fx, fy);
                Mesh meshB = second.BuildGround(fx, fy);
                meshA.GetUVs(1, a);
                meshB.GetUVs(1, b);
                Assert.That(b, Is.EqualTo(a));
                Assert.That(meshB.vertices, Is.EqualTo(meshA.vertices));
                Assert.That(meshB.triangles, Is.EqualTo(meshA.triangles));
                Object.DestroyImmediate(meshA);
                Object.DestroyImmediate(meshB);
            }
        }

        // Soil at a point of the floor, interpolated between the four lattice points around it.
        private float SoilAt(float x, float z)
        {
            int x0 = Mathf.FloorToInt(x / 2f) * 2;
            int z0 = Mathf.FloorToInt(z / 2f) * 2;
            float fx = (x - x0) / 2f;
            float fz = (z - z0) / 2f;
            float bottom = Mathf.Lerp(Lattice(x0, z0), Lattice(x0 + 2, z0), fx);
            float top = Mathf.Lerp(Lattice(x0, z0 + 2), Lattice(x0 + 2, z0 + 2), fx);
            return Mathf.Lerp(bottom, top, fz);
        }

        private float Lattice(int x, int z)
        {
            return _soil.TryGetValue(Key(x, z), out float soil) ? soil : 0f;
        }

        private static bool OnLattice(Vector2 uv)
        {
            return Mathf.Abs(uv.x - Mathf.Round(uv.x / 2f) * 2f) < 0.001f && Mathf.Abs(uv.y - Mathf.Round(uv.y / 2f) * 2f) < 0.001f;
        }

        private static long Key(float x, float z)
        {
            return ((long)Mathf.RoundToInt(x) << 32) | (uint)Mathf.RoundToInt(z);
        }
    }
}
