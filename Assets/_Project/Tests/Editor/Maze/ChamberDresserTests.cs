using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// Checks the planned dressing of the chambers: that it repeats for a seed, keeps out of
    /// the walls and the places the game needs clear, leaves the main route walkable, has a
    /// pool in every cistern and stays inside its budgets. The checks recompute the clear
    /// places from the region data instead of trusting <see cref="ChamberLayout"/>.
    /// </summary>
    public sealed class ChamberDresserTests
    {
        private static readonly int[] s_seeds = { 1977, 42, 7 };

        // Region-wide budgets; the frame-time and start-up measurements were made against these.
        private const int PropBudget = 1400;
        private const int SolidPropBudget = 750;
        private const int ModelTriangleBudget = 3500000;

        // A lane this wide must lead along the main route through every chamber.
        private const float LaneWidth = 1.5f;
        private const float RasterCell = 0.15f;

        private readonly Dictionary<int, (RegionData region, RegionDressing plan)> _plans = new Dictionary<int, (RegionData, RegionDressing)>();

        private (RegionData region, RegionDressing plan) Get(int seed)
        {
            if (!_plans.TryGetValue(seed, out (RegionData, RegionDressing) entry))
            {
                RegionData region = RegionGenerator.Generate(seed);
                entry = (region, ChamberDresser.Plan(region));
                _plans.Add(seed, entry);
            }

            return entry;
        }

        [Test]
        public void Plan_IsTheSameForTheSameSeed()
        {
            (RegionData region, RegionDressing plan) = Get(1977);
            RegionDressing again = ChamberDresser.Plan(RegionGenerator.Generate(1977));
            Assert.That(again.Props.Count, Is.EqualTo(plan.Props.Count));
            Assert.That(again.Pools.Count, Is.EqualTo(plan.Pools.Count));
            Assert.That(again.ComputeChecksum(), Is.EqualTo(plan.ComputeChecksum()));

            RegionDressing other = ChamberDresser.Plan(RegionGenerator.Generate(1978));
            Assert.That(other.ComputeChecksum(), Is.Not.EqualTo(plan.ComputeChecksum()), "another seed should dress the region differently");
            Assert.That(region.WorldSeed, Is.EqualTo(1977));
        }

        [Test]
        public void EveryChamberKind_IsDressed([ValueSource(nameof(s_seeds))] int seed)
        {
            (RegionData region, RegionDressing plan) = Get(seed);
            var dressed = new HashSet<ChamberKind>();
            foreach (PropPlacement prop in plan.Props)
            {
                // The torches at the gates belong to no chamber.
                if (prop.Chamber >= 0)
                {
                    dressed.Add(region.Chambers[prop.Chamber].Kind);
                }
            }

            foreach (Chamber chamber in region.Chambers)
            {
                Assert.That(dressed, Does.Contain(chamber.Kind), $"no {chamber.Kind} chamber got any props");
            }

            Assert.That(plan.Count(PropKind.RubbleBlock), Is.GreaterThan(50), "rubble blocks");
            Assert.That(plan.Count(PropKind.DeadTree), Is.GreaterThan(0), "dead trees");
            Assert.That(plan.Count(PropKind.FirePit), Is.GreaterThan(0), "fire pits");
            Assert.That(plan.Count(PropKind.WallTorch), Is.GreaterThan(4), "wall torches");
        }

        [Test]
        public void NewProps_AppearAcrossTheSeeds()
        {
            var seen = new HashSet<PropKind>();
            foreach (int seed in new[] { 1977, 42, 7, 3, 11, 2024 })
            {
                foreach (PropPlacement prop in Get(seed).plan.Props)
                {
                    seen.Add(prop.Kind);
                }
            }

            foreach (PropKind kind in new[]
                     {
                         PropKind.Cage, PropKind.CageFallen, PropKind.Brazier, PropKind.WallTorch, PropKind.Chain, PropKind.ChainManacle,
                         PropKind.Bedroll, PropKind.BedrollRolled, PropKind.Femur, PropKind.Rib, PropKind.BonesPile, PropKind.Skull,
                     })
            {
                Assert.That(seen, Does.Contain(kind), $"no {kind} in six regions");
            }
        }

        [Test]
        public void EveryGate_HasTorchesOnItsCorridorWalls([ValueSource(nameof(s_seeds))] int seed)
        {
            (RegionData region, RegionDressing plan) = Get(seed);
            for (int side = 0; side < 4; side++)
            {
                Vector3 gate = region.GetNodeCenter(region.GetGateNode((MazeDirection)side));
                int torches = 0;
                foreach (PropPlacement prop in plan.Props)
                {
                    if (prop.Kind == PropKind.WallTorch && Vector2.Distance(new Vector2(prop.Position.x, prop.Position.z), new Vector2(gate.x, gate.z)) < 4.5f)
                    {
                        torches++;
                        Assert.That(prop.Lit, Is.True, "gate torches burn");
                        Assert.That(prop.Position.y, Is.InRange(1.5f, 2.1f), "gate torches hang at head height");
                    }
                }

                Assert.That(torches, Is.InRange(1, 2), $"torches at the {(MazeDirection)side} gate");
            }
        }

        [Test]
        public void GateTorches_HangOnTheCorridorWallsOrOnThePiers([ValueSource(nameof(s_seeds))] int seed)
        {
            (RegionData region, RegionDressing plan) = Get(seed);
            int onPiers = 0;
            foreach (PropPlacement prop in plan.Props)
            {
                if (prop.Kind != PropKind.WallTorch || !NearGate(region, prop.Position, out Vector3 gate, out Vector3 outward))
                {
                    continue;
                }

                Vector3 back = prop.Position + prop.Rotation * new Vector3(0f, 0f, -prop.Size.z * 0.5f - 0.15f);
                Vector2Int tile = region.WorldToTile(back);
                if (region.IsWallTile(tile.x, tile.y))
                {
                    continue;
                }

                // Otherwise its plate is on the front of a pier: 0.6 m proud of the boundary wall,
                // 2-3 m to the side of the middle of the opening.
                Vector3 plate = prop.Position + prop.Rotation * new Vector3(0f, 0f, -prop.Size.z * 0.5f);
                Vector3 offset = plate - gate;
                float forward = Vector3.Dot(offset, outward);
                float side = Mathf.Abs(Vector3.Dot(offset, Vector3.Cross(Vector3.up, outward)));
                Assert.That(forward, Is.InRange(1.3f, 1.45f), $"torch at {prop.Position} should hang on the front of a pier");
                Assert.That(side, Is.InRange(2.1f, 2.9f), $"torch at {prop.Position} should hang on a pier, not beside it");
                Assert.That(Vector3.Dot(prop.Rotation * Vector3.forward, outward), Is.LessThan(-0.99f), "a pier torch leans into the region");
                onPiers++;
            }

            Assert.That(onPiers, Is.GreaterThan(0), "some gate opens to a floor that runs along the boundary");
        }

        [Test]
        public void HangingCages_HangOnAChainFixedInTheWall([ValueSource(nameof(s_seeds))] int seed)
        {
            (RegionData region, RegionDressing plan) = Get(seed);
            int cages = 0;
            foreach (PropPlacement cage in plan.Props)
            {
                if (cage.Kind != PropKind.Cage)
                {
                    continue;
                }

                cages++;
                var ring = new Vector3(cage.Position.x, cage.Position.y + cage.Size.y, cage.Position.z);
                Assert.That(cage.Position.y, Is.InRange(0.3f, 1.1f), "the cage hangs a little above the ground");

                // Follow the chain from the ring: each link's bottom where the last one ended.
                Vector3 end = ring;
                int links = 0;
                bool found = true;
                while (found)
                {
                    found = false;
                    foreach (PropPlacement link in plan.Props)
                    {
                        if (link.Kind == PropKind.Chain && Vector3.Distance(link.Position, end) < (links == 0 ? 0.06f : 0.06f + 0.03f))
                        {
                            Vector3 top = link.Position + link.Rotation * new Vector3(0f, link.Size.y, 0f);
                            if (top.y <= end.y)
                            {
                                continue;
                            }

                            Assert.That(Vector3.Angle(link.Rotation * Vector3.up, Vector3.up), Is.LessThan(15f), "the chain hangs nearly plumb");
                            end = top - (link.Rotation * Vector3.up) * 0.03f;
                            links++;
                            found = true;
                            break;
                        }
                    }
                }

                Assert.That(links, Is.InRange(2, 3), $"chain links above the cage at {cage.Position}");

                // The top of the chain is at the wall face.
                Vector2Int tile = Vector2Int.zero;
                bool wall = false;
                for (int d = 0; d < 4 && !wall; d++)
                {
                    Vector3 probe = end + MazeDirections.ToVector3((MazeDirection)d) * 0.15f;
                    tile = region.WorldToTile(probe);
                    wall = region.IsWallTile(tile.x, tile.y) && region.GetWallHeight(tile.x, tile.y) > end.y;
                }

                Assert.That(wall, Is.True, $"the chain of the cage at {cage.Position} ends in the air at {end}");
            }

            Assert.That(cages, Is.GreaterThan(0), "hanging cages in the region");
        }

        [Test]
        public void GreatCourtyards_HaveAStatueAndAWell()
        {
            int great = 0;
            foreach (int seed in new[] { 1977, 42, 7, 3, 11, 2024 })
            {
                (RegionData region, RegionDressing plan) = Get(seed);
                foreach (Chamber chamber in region.Chambers)
                {
                    if (chamber.Kind != ChamberKind.Courtyard || new ChamberLayout(region, chamber).Area <= 1600f)
                    {
                        continue;
                    }

                    great++;
                    int statues = 0;
                    int wells = 0;
                    foreach (PropPlacement prop in plan.Props)
                    {
                        if (prop.Chamber == chamber.Index)
                        {
                            statues += prop.Kind == PropKind.Statue ? 1 : 0;
                            wells += prop.Kind == PropKind.Well ? 1 : 0;
                        }
                    }

                    Assert.That(statues, Is.EqualTo(1), $"statues in the great courtyard {chamber.Index} of seed {seed}");
                    Assert.That(wells, Is.EqualTo(1), $"wells in the great courtyard {chamber.Index} of seed {seed}");
                }
            }

            Assert.That(great, Is.GreaterThan(0), "great courtyards in six regions");
        }

        [Test]
        public void WallMountedProps_HangInFrontOfAWall([ValueSource(nameof(s_seeds))] int seed)
        {
            (RegionData region, RegionDressing plan) = Get(seed);
            foreach (PropPlacement prop in plan.Props)
            {
                if (prop.Kind != PropKind.WallTorch && prop.Kind != PropKind.ChainManacle)
                {
                    continue;
                }

                // Gate torches may hang on the piers of the gatehouse instead (checked above).
                if (prop.Kind == PropKind.WallTorch && NearGate(region, prop.Position, out Vector3 _, out Vector3 _))
                {
                    continue;
                }

                // Behind the plate (its -Z) there is a wall within a few centimetres.
                Vector3 back = prop.Position + prop.Rotation * new Vector3(0f, 0f, -prop.Size.z * 0.5f - 0.15f);
                Vector2Int tile = region.WorldToTile(back);
                Assert.That(region.IsWallTile(tile.x, tile.y), Is.True, $"{prop.Kind} at {prop.Position} hangs in the air");
            }
        }

        [Test]
        public void NoProp_ReachesIntoAWall([ValueSource(nameof(s_seeds))] int seed)
        {
            (RegionData region, RegionDressing plan) = Get(seed);
            var corners = new Vector2[4];
            foreach (PropPlacement prop in plan.Props)
            {
                PropFootprint footprint = prop.Footprint;
                footprint.GetCorners(corners);

                // The corners, the edges between them and the middle: every point on a floor tile.
                for (int c = 0; c < 4; c++)
                {
                    Vector2 a = corners[c];
                    Vector2 b = corners[(c + 1) & 3];
                    for (int s = 0; s <= 8; s++)
                    {
                        Vector2 point = Vector2.Lerp(a, b, s / 8f);
                        Vector2Int tile = region.WorldToTile(new Vector3(point.x, 0f, point.y));
                        Assert.That(region.IsFloorTile(tile.x, tile.y), Is.True,
                            $"{prop.Kind} of chamber {prop.Chamber} at {prop.Position} reaches into the wall at {point}");
                        Assert.That(region.GetChamberIndexAtTile(tile.x, tile.y), Is.EqualTo(prop.Chamber),
                            $"{prop.Kind} of chamber {prop.Chamber} at {prop.Position} reaches out of its chamber at {point}");
                    }
                }
            }
        }

        [Test]
        public void SolidProps_KeepClearOfDoorsAndGameNodes([ValueSource(nameof(s_seeds))] int seed)
        {
            (RegionData region, RegionDressing plan) = Get(seed);

            var points = new List<(Vector2 point, string what)>();
            AddPoint(points, region, region.StartNode, "the start");
            AddPoint(points, region, region.GateNode, "the gate");
            foreach (Vector2Int node in region.LootNodes)
            {
                AddPoint(points, region, node, "loot");
            }

            foreach (Vector2Int node in region.EnemySpawnNodes)
            {
                AddPoint(points, region, node, "an enemy spawn");
            }

            foreach (PropPlacement prop in plan.Props)
            {
                if (!prop.Solid)
                {
                    continue;
                }

                foreach ((Vector2 point, string what) in points)
                {
                    Assert.That(prop.Footprint.DistanceTo(point), Is.GreaterThanOrEqualTo(ChamberLayout.PointClearance - 0.001f),
                        $"{prop.Kind} at {prop.Position} stands too close to {what} at {point}");
                }

                Assert.That(prop.Chamber, Is.GreaterThanOrEqualTo(0), $"solid {prop.Kind} outside a chamber");

                // The opening of every door of the chamber, from one side of the doorway to the other.
                foreach (MazeDoor door in region.Chambers[prop.Chamber].Doors)
                {
                    Vector3 inside = region.GetNodeCenter(door.InsideNode);
                    Vector3 outward = MazeDirections.ToVector3(door.Direction);
                    var middle = new Vector2(inside.x + outward.x * 2f, inside.z + outward.z * 2f);
                    var along = new Vector2(-outward.z, outward.x);
                    float distance = prop.Footprint.DistanceTo(middle - along * 2f, middle + along * 2f);
                    Assert.That(distance, Is.GreaterThanOrEqualTo(ChamberLayout.DoorClearance - 0.001f),
                        $"{prop.Kind} at {prop.Position} stands {distance:F2} m from a door of chamber {prop.Chamber}");
                }
            }
        }

        [Test]
        public void MainRoute_StaysWalkablePastTheProps([ValueSource(nameof(s_seeds))] int seed)
        {
            (RegionData region, RegionDressing plan) = Get(seed);
            IReadOnlyList<Vector2Int> route = region.MainRoute;
            int checkedChambers = 0;

            foreach (Chamber chamber in region.Chambers)
            {
                int first = -1;
                int last = -1;
                for (int i = 0; i < route.Count; i++)
                {
                    if (chamber.Contains(route[i]))
                    {
                        if (first < 0)
                        {
                            first = i;
                        }

                        last = i;
                    }
                }

                if (first < 0)
                {
                    continue;
                }

                // From the corridor node before the chamber to the one after it (or the route's ends).
                Vector2Int from = route[Mathf.Max(0, first - 1)];
                Vector2Int to = route[Mathf.Min(route.Count - 1, last + 1)];
                Assert.That(LanePasses(region, plan, chamber, from, to), Is.True,
                    $"no {LaneWidth} m lane along the main route through {chamber.Kind} chamber {chamber.Index} (seed {seed})");
                checkedChambers++;
            }

            Assert.That(checkedChambers, Is.GreaterThan(0), "the main route should cross at least one chamber");
        }

        [Test]
        public void EveryCistern_HasAPool([ValueSource(nameof(s_seeds))] int seed)
        {
            (RegionData region, RegionDressing plan) = Get(seed);
            foreach (Chamber chamber in region.Chambers)
            {
                if (chamber.Kind != ChamberKind.Cistern)
                {
                    continue;
                }

                WaterPool pool = null;
                foreach (WaterPool candidate in plan.Pools)
                {
                    if (candidate.Chamber == chamber.Index)
                    {
                        pool = candidate;
                    }
                }

                Assert.That(pool, Is.Not.Null, $"cistern {chamber.Index} has no water");
                Vector3 centre = chamber.WorldCenter;
                Assert.That(pool.ShoreDistance(new Vector2(centre.x, centre.z)), Is.GreaterThan(0.5f), "the middle of a cistern should be under water");

                // The water stays on the chamber floor, short of the walls.
                for (int i = 0; i < 64; i++)
                {
                    float angle = i * Mathf.PI * 2f / 64f;
                    var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    for (float r = 0f; r < 60f; r += 0.25f)
                    {
                        Vector2 point = new Vector2(centre.x, centre.z) + direction * r;
                        if (pool.ShoreDistance(point) <= 0f)
                        {
                            break;
                        }

                        Assert.That(point.x, Is.InRange(chamber.WorldMin.x + 0.3f, chamber.WorldMax.x - 0.3f));
                        Assert.That(point.y, Is.InRange(chamber.WorldMin.z + 0.3f, chamber.WorldMax.z - 0.3f));
                    }
                }
            }

            foreach (WaterPool pool in plan.Pools)
            {
                Assert.That(region.Chambers[pool.Chamber].Kind, Is.EqualTo(ChamberKind.Cistern), "water only in cisterns");
            }
        }

        [Test]
        public void Counts_StayInsideBudgets([ValueSource(nameof(s_seeds))] int seed)
        {
            (RegionData region, RegionDressing plan) = Get(seed);
            int solid = 0;
            int lit = 0;
            int lights = 0;
            long triangles = 0;
            var heavyPerChamber = new Dictionary<int, int>();

            foreach (PropPlacement prop in plan.Props)
            {
                solid += prop.Solid ? 1 : 0;
                lit += prop.Lit && prop.Kind == PropKind.FirePit ? 1 : 0;
                lights += prop.Lit && prop.Kind != PropKind.FirePit ? 1 : 0;
                Assert.That(prop.Lit, Is.EqualTo(prop.Lit && PropCatalog.TryGetFlameSocket(prop.Kind, out Vector3 _)), $"a {prop.Kind} cannot burn");
                triangles += ModelTriangles(prop.Kind);

                if (prop.Kind == PropKind.Stump || prop.Kind == PropKind.StumpWide || prop.Kind == PropKind.FallenTrunk)
                {
                    heavyPerChamber.TryGetValue(prop.Chamber, out int count);
                    heavyPerChamber[prop.Chamber] = count + 1;
                }
            }

            Assert.That(plan.Props.Count, Is.LessThanOrEqualTo(PropBudget), "props in the region");
            Assert.That(solid, Is.LessThanOrEqualTo(SolidPropBudget), "solid props in the region");
            Assert.That(lit, Is.LessThanOrEqualTo(ChamberDresser.MaxLitFires), "lit fires in the region");
            Assert.That(lights, Is.LessThanOrEqualTo(ChamberDresser.MaxLitLights), "burning braziers, torches and lamps in the region");
            Assert.That(triangles, Is.LessThanOrEqualTo(ModelTriangleBudget), "triangles of the scanned models at full detail");
            foreach (KeyValuePair<int, int> heavy in heavyPerChamber)
            {
                Assert.That(heavy.Value, Is.LessThanOrEqualTo(3), $"stumps and fallen trunks (35-42 thousand triangles each) in chamber {heavy.Key}");
            }

            Assert.That(region.Chambers.Count, Is.GreaterThan(0));
        }

        [Test]
        public void SolidProps_AreNotOvergrown()
        {
            (RegionData region, RegionDressing plan) = Get(1977);
            var planner = new VegetationPlanner(region);
            int plants = 0;
            int poking = 0;

            for (int fy = 0; fy < region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < region.FragmentsX; fx++)
                {
                    FragmentVegetationPlan vegetation = planner.Plan(fx, fy);
                    foreach (GroundPlant plant in vegetation.GrassTufts)
                    {
                        Count(plant);
                    }

                    foreach (GroundPlant plant in vegetation.Ferns)
                    {
                        Count(plant);
                    }
                }
            }

            void Count(GroundPlant plant)
            {
                if (plant.ChamberIndex < 0)
                {
                    return;
                }

                plants++;
                var point = new Vector2(plant.Position.x, plant.Position.z);
                foreach (PropPlacement prop in plan.Props)
                {
                    // A tuft well inside a solid prop that it outgrows shows through it.
                    if (prop.Solid && prop.Chamber == plant.ChamberIndex && plant.Height > prop.Top
                        && prop.Footprint.DistanceTo(point) <= 0f && InsideBy(prop.Footprint, point, 0.15f))
                    {
                        poking++;
                        return;
                    }
                }
            }

            Assert.That(plants, Is.GreaterThan(1000));
            Assert.That(poking, Is.LessThanOrEqualTo(plants / 200), $"{poking} of {plants} chamber plants grow through a solid prop");
        }

        // ---- Helpers ----

        private static void AddPoint(List<(Vector2, string)> points, RegionData region, Vector2Int node, string what)
        {
            Vector3 centre = region.GetNodeCenter(node);
            points.Add((new Vector2(centre.x, centre.z), what));
        }

        // Within 4.5 m of the middle of a gate node; `outward` points through the gate.
        private static bool NearGate(RegionData region, Vector3 position, out Vector3 gate, out Vector3 outward)
        {
            for (int side = 0; side < 4; side++)
            {
                gate = region.GetNodeCenter(region.GetGateNode((MazeDirection)side));
                outward = MazeDirections.ToVector3((MazeDirection)side);
                if (Vector2.Distance(new Vector2(position.x, position.z), new Vector2(gate.x, gate.z)) < 4.5f)
                {
                    return true;
                }
            }

            gate = default;
            outward = default;
            return false;
        }

        private static bool InsideBy(PropFootprint footprint, Vector2 point, float depth)
        {
            Vector2 d = point - footprint.Center;
            return Mathf.Abs(Vector2.Dot(d, footprint.Axis)) <= footprint.HalfLength - depth
                && Mathf.Abs(Vector2.Dot(d, footprint.Side)) <= footprint.HalfWidth - depth;
        }

        private static int ModelTriangles(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.Boulder: return 6400;
                case PropKind.BoulderLong:
                case PropKind.BoulderFlat:
                case PropKind.BoulderSmall: return 12000;
                case PropKind.Rock: return 1332;
                case PropKind.Stone: return 1116;
                case PropKind.StoneRow: return 13994;
                case PropKind.FirePit: return 3887;
                case PropKind.Crate: return 6576;
                case PropKind.CrateLarge: return 5176;
                case PropKind.Bucket: return 5116;
                case PropKind.OilLamp: return 7200;
                case PropKind.Lantern: return 8321;
                case PropKind.DeadTrunk: return 17978;
                case PropKind.Stump: return 34999;
                case PropKind.StumpWide: return 38000;
                case PropKind.Branches: return 16803;
                case PropKind.Ladder: return 8492;
                case PropKind.FallenTrunk: return 41564;
                case PropKind.Cage:
                case PropKind.CageFallen: return 5083;
                case PropKind.Brazier: return 4362;
                case PropKind.WallTorch: return 3593;
                case PropKind.Chain: return 1680;
                case PropKind.ChainManacle: return 1182;
                case PropKind.Bedroll: return 2456;
                case PropKind.BedrollRolled: return 1496;
                case PropKind.Femur: return 1200;
                case PropKind.Rib: return 252;
                case PropKind.BonesPile: return 1330;
                case PropKind.Skull: return 3800;
                case PropKind.Well: return 19700;
                case PropKind.Statue: return 19280;
                case PropKind.Barrel: return 10820;
                case PropKind.CookingPot: return 3344;
                case PropKind.Axe: return 2218;
                default: return 0;
            }
        }

        // Rasterises the walls and the solid props around a chamber, keeps the cells at least
        // half a lane width from anything blocked, and looks for a way between two nodes.
        private static bool LanePasses(RegionData region, RegionDressing plan, Chamber chamber, Vector2Int fromNode, Vector2Int toNode)
        {
            Vector3 min = chamber.WorldMin - new Vector3(7f, 0f, 7f);
            Vector3 max = chamber.WorldMax + new Vector3(7f, 0f, 7f);
            int width = Mathf.CeilToInt((max.x - min.x) / RasterCell);
            int height = Mathf.CeilToInt((max.z - min.z) / RasterCell);
            var blocked = new bool[width * height];

            var solids = new List<PropFootprint>();
            foreach (PropPlacement prop in plan.Props)
            {
                // Props stand only in chambers, and chambers keep a node apart from each other.
                if (prop.Solid && prop.Chamber == chamber.Index)
                {
                    solids.Add(prop.Footprint);
                }
            }

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    var point = new Vector2(min.x + (x + 0.5f) * RasterCell, min.z + (y + 0.5f) * RasterCell);
                    Vector2Int tile = region.WorldToTile(new Vector3(point.x, 0f, point.y));
                    bool wall = !region.IsFloorTile(tile.x, tile.y);
                    if (!wall)
                    {
                        foreach (PropFootprint footprint in solids)
                        {
                            if (footprint.DistanceTo(point) <= 0f)
                            {
                                wall = true;
                                break;
                            }
                        }
                    }

                    blocked[y * width + x] = wall;
                }
            }

            // A cell is a lane centre when nothing blocked lies within half the lane width.
            int reach = Mathf.CeilToInt(LaneWidth * 0.5f / RasterCell);
            var offsets = new List<Vector2Int>();
            for (int dy = -reach; dy <= reach; dy++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    if ((dx * dx + dy * dy) * RasterCell * RasterCell < LaneWidth * LaneWidth * 0.25f)
                    {
                        offsets.Add(new Vector2Int(dx, dy));
                    }
                }
            }

            var open = new bool[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool clear = true;
                    foreach (Vector2Int o in offsets)
                    {
                        int px = x + o.x;
                        int py = y + o.y;
                        if (px < 0 || py < 0 || px >= width || py >= height || blocked[py * width + px])
                        {
                            clear = false;
                            break;
                        }
                    }

                    open[y * width + x] = clear;
                }
            }

            Vector2Int start = Cell(region.GetNodeCenter(fromNode), min);
            Vector2Int goal = Cell(region.GetNodeCenter(toNode), min);
            if (!open[start.y * width + start.x] || !open[goal.y * width + goal.x])
            {
                return false;
            }

            var seen = new bool[width * height];
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            seen[start.y * width + start.x] = true;
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                if (cell == goal)
                {
                    return true;
                }

                for (int d = 0; d < 4; d++)
                {
                    int nx = cell.x + (d == 0 ? 1 : d == 1 ? -1 : 0);
                    int ny = cell.y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                    {
                        continue;
                    }

                    int index = ny * width + nx;
                    if (open[index] && !seen[index])
                    {
                        seen[index] = true;
                        queue.Enqueue(new Vector2Int(nx, ny));
                    }
                }
            }

            return false;
        }

        private static Vector2Int Cell(Vector3 position, Vector3 min)
        {
            return new Vector2Int(Mathf.FloorToInt((position.x - min.x) / RasterCell), Mathf.FloorToInt((position.z - min.z) / RasterCell));
        }
    }
}
