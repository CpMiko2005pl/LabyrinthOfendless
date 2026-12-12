using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Landmarks;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Wildlife
{
    /// <summary>
    /// Where the ravens of a region sit: wall tops over corridors and chambers, the upper
    /// branches of standing dead trees and the crowns of whole towers. A pure function of the
    /// generated region (its tiles, wall heights, dressing and landmarks), so the same seed always
    /// gives the same perches and the same flocks. Perches are drawn by weighted sampling: near
    /// the nodes where enemies start or loot lies, and on trees, the ravens are more likely to
    /// sit. The first <see cref="RavenPlan.FlockCount"/> perches hold a flock each; the rest wait
    /// empty for flocks that move.
    /// </summary>
    public static class RavenPerches
    {
        /// <summary>The kind field of the spot id (0 enemies, 1 loot, 2 hideouts, 3 notes, 4 bell lines).</summary>
        public const int SpotKind = 9;

        /// <summary>No perch is lower than this above the ground under it, metres (a boulder or a log; most are higher).</summary>
        public const float MinHeight = 1.4f;

        /// <summary>Perches up to this height count as low: a bird there is seen from the floor, near, and often against the sky.</summary>
        public const float LowHeight = 4.2f;

        /// <summary>Perches above this height count as high (a tall wall top, a great tree, a tower).</summary>
        public const float HighHeight = 6f;

        /// <summary>No two high perches of a region are closer than this, metres: about what the floor sees of the wall tops.</summary>
        public const float HighSpacing = 40f;

        /// <summary>Weight of a low perch against a high one when perches are drawn.</summary>
        public const float LowWeight = 3.5f;

        /// <summary>Weight of a medium perch (between <see cref="LowHeight"/> and <see cref="HighHeight"/>).</summary>
        public const float MidWeight = 1.8f;

        /// <summary>The lowest branch a tree's birds sit on, metres.</summary>
        public const float LowestSeat = 2.5f;

        /// <summary>Flocks that start in a region of 64 x 64 nodes.</summary>
        public const int FlocksPerRegion = 34;

        /// <summary>All perches of a region, flocks' homes included.</summary>
        public const int PerchesPerRegion = 110;

        /// <summary>No two perches of a region are closer than this, metres.</summary>
        public const float MinSpacing = 12f;

        public const int MinFlock = 3;
        public const int MaxFlock = 9;

        /// <summary>Wall perches lie this far from the middle of the wall toward the side they watch (the rim is at 1 m).</summary>
        public const float RimOffset = 0.88f;

        /// <summary>How far along a 4 m wall slab birds may sit from its middle.</summary>
        public const float WallHalfLength = 1.6f;

        /// <summary>A perch this many nodes from an enemy or loot node or closer counts as near them.</summary>
        public const int LureNodes = 2;

        private const float LureNearPrey = 3f;
        private const float LureTree = 2.2f;
        private const float LureTower = 0.6f;
        private const float LureChamber = 1.3f;
        private const int Salt = 0x52AF;

        private struct Candidate
        {
            public RavenPerch Perch;
            public float Key;
        }

        public static RavenPlan Plan(RegionBundle bundle)
        {
            return Plan(bundle.Region, bundle.Dressing != null ? bundle.Dressing.Props : null, bundle.Landmarks);
        }

        public static RavenPlan Plan(RegionData region, IReadOnlyList<PropPlacement> props, IReadOnlyList<Landmark> landmarks)
        {
            int seed = MazeHash.Combine(region.WorldSeed, Salt);
            bool[] lure = LureMask(region);
            var candidates = new List<Candidate>(2048);
            AddWalls(region, seed, lure, candidates);
            AddTrees(region, seed, lure, props, landmarks, candidates);
            AddTowers(region, seed, landmarks, candidates);
            AddProps(region, seed, lure, props, candidates);

            // Weighted sampling without replacement: the largest u^(1/w) win.
            candidates.Sort((a, b) => a.Key != b.Key ? b.Key.CompareTo(a.Key) : a.Perch.Id.CompareTo(b.Perch.Id));
            var chosen = new List<RavenPerch>(PerchesPerRegion);
            float spacing = MinSpacing * MinSpacing;
            for (int i = 0; i < candidates.Count && chosen.Count < PerchesPerRegion; i++)
            {
                RavenPerch perch = candidates[i].Perch;
                bool free = true;
                bool high = IsHigh(perch);
                float highSpacing = HighSpacing * HighSpacing;
                for (int j = 0; j < chosen.Count && free; j++)
                {
                    Vector3 d = chosen[j].Centre - perch.Centre;
                    float flat = d.x * d.x + d.z * d.z;
                    free = flat >= spacing && !(high && IsHigh(chosen[j]) && flat < highSpacing);
                }

                if (free)
                {
                    chosen.Add(perch);
                }
            }

            int flocks = Mathf.Min(FlocksPerRegion, chosen.Count);
            for (int i = 0; i < flocks; i++)
            {
                RavenPerch perch = chosen[i];
                uint roll = MazeHash.Hash(seed, region.Coordinates.x, region.Coordinates.y, (int)(perch.Id & 0xFFFFF) ^ 0x5A5A);
                perch.FlockSize = MinFlock + (int)(roll % (uint)(MaxFlock - MinFlock + 1));
            }

            return new RavenPlan(region.Coordinates, chosen, flocks);
        }

        /// <summary>
        /// True for nodes at most <see cref="LureNodes"/> from a node where enemies start, and for the
        /// nodes where loot lies (loot is everywhere; a wider ring round it would cover most of a region).
        /// </summary>
        public static bool[] LureMask(RegionData region)
        {
            var mask = new bool[region.NodesX * region.NodesY];
            Mark(region, region.EnemySpawnNodes, LureNodes, mask);
            Mark(region, region.LootNodes, 0, mask);
            return mask;
        }

        private static void Mark(RegionData region, IReadOnlyList<Vector2Int> nodes, int radius, bool[] mask)
        {
            if (nodes == null)
            {
                return;
            }

            for (int i = 0; i < nodes.Count; i++)
            {
                Vector2Int n = nodes[i];
                for (int y = n.y - radius; y <= n.y + radius; y++)
                {
                    for (int x = n.x - radius; x <= n.x + radius; x++)
                    {
                        if (region.ContainsNode(x, y))
                        {
                            mask[y * region.NodesX + x] = true;
                        }
                    }
                }
            }
        }

        /// <summary>True for a perch high enough that only a few of them may be in sight at once.</summary>
        public static bool IsHigh(RavenPerch perch)
        {
            return perch.Height > HighHeight;
        }

        /// <summary>The weight a perch's height gives it: low ones are drawn more often, so more flocks sit where the floor sees them near.</summary>
        public static float HeightWeight(float height)
        {
            return height <= LowHeight ? LowWeight : height <= HighHeight ? MidWeight : 1f;
        }

        public static bool IsNearPrey(RegionData region, bool[] lure, Vector3 regionPosition)
        {
            int x = MazeMetrics.WorldToNode(regionPosition.x);
            int y = MazeMetrics.WorldToNode(regionPosition.z);
            return region.ContainsNode(x, y) && lure[y * region.NodesX + x];
        }

        // ---- Wall tops ----

        private static void AddWalls(RegionData region, int seed, bool[] lure, List<Candidate> candidates)
        {
            for (int ty = 1; ty < region.TilesY - 1; ty++)
            {
                for (int tx = 1; tx < region.TilesX - 1; tx++)
                {
                    bool thickAlongX = MazeMetrics.IsWallStrip(tx);
                    // A slab: one coordinate on a wall strip, the other on a cell (pillars are skipped).
                    if (thickAlongX == MazeMetrics.IsWallStrip(ty) || !region.IsWallTile(tx, ty))
                    {
                        continue;
                    }

                    float height = region.GetWallHeight(tx, ty);
                    if (height < MinHeight || region.IsBoundaryTile(tx, ty) || region.IsGateTile(tx, ty)
                        || region.IsHideoutDoorTile(tx, ty))
                    {
                        continue;
                    }

                    uint hash = MazeHash.Hash(seed, region.Coordinates.x * 4096 + tx, region.Coordinates.y * 4096 + ty, 1);
                    int sideSign = (hash & 1u) == 0 ? 1 : -1;
                    Vector2Int floor = Side(tx, ty, thickAlongX, sideSign);
                    if (!Watchable(region, floor))
                    {
                        sideSign = -sideSign;
                        floor = Side(tx, ty, thickAlongX, sideSign);
                        if (!Watchable(region, floor))
                        {
                            continue;
                        }
                    }

                    Vector3 lookOut = thickAlongX ? new Vector3(sideSign, 0f, 0f) : new Vector3(0f, 0f, sideSign);
                    Vector3 along = thickAlongX ? Vector3.forward : Vector3.right;
                    Vector3 centre = region.GetTileCenter(tx, ty) + lookOut * RimOffset;
                    centre.y = height;

                    float weight = HeightWeight(height);
                    if (IsNearPrey(region, lure, region.GetTileCenter(floor.x, floor.y)))
                    {
                        weight *= LureNearPrey;
                    }

                    if (region.GetChamberIndexAtTile(floor.x, floor.y) >= 0)
                    {
                        weight *= LureChamber;
                    }

                    long id = MakeId(region.Coordinates, 0, ty * region.TilesX + tx);
                    var perch = new RavenPerch(id, region.Coordinates, RavenPerchKind.WallTop, centre, along, lookOut, WallHalfLength, weight, hash)
                    {
                        Height = height,
                    };
                    candidates.Add(new Candidate { Perch = perch, Key = Key(hash, weight) });
                }
            }
        }

        private static Vector2Int Side(int tx, int ty, bool thickAlongX, int sign)
        {
            return thickAlongX ? new Vector2Int(tx + sign, ty) : new Vector2Int(tx, ty + sign);
        }

        /// <summary>A floor tile someone walks on and can look up from: not a hideout room under its stone roof.</summary>
        private static bool Watchable(RegionData region, Vector2Int floor)
        {
            return region.IsFloorTile(floor.x, floor.y) && !region.IsHideoutRoomTile(floor.x, floor.y)
                && !region.IsHideoutDoorTile(floor.x, floor.y);
        }

        // ---- Trees ----

        private static void AddTrees(RegionData region, int seed, bool[] lure, IReadOnlyList<PropPlacement> props,
            IReadOnlyList<Landmark> landmarks, List<Candidate> candidates)
        {
            if (props != null)
            {
                for (int i = 0; i < props.Count; i++)
                {
                    PropPlacement prop = props[i];
                    if (prop.Kind != PropKind.DeadTree)
                    {
                        continue;
                    }

                    DeadTreeMeshBuilder.ReadShape(prop.Scale, out float height, out float squeeze, out float lean);
                    var shape = new RavenPerch.TreeShape(prop.Seed, height, squeeze, lean, prop.Rotation, false);
                    AddTree(region, seed, lure, prop.Position, shape, 0x10000 + i, candidates);
                }
            }

            if (landmarks != null)
            {
                for (int i = 0; i < landmarks.Count; i++)
                {
                    Landmark landmark = landmarks[i];
                    if (landmark.Kind != LandmarkKind.GreatTree)
                    {
                        continue;
                    }

                    var shape = new RavenPerch.TreeShape(landmark.Seed, landmark.Height, 1f, 0f, Quaternion.identity, true);
                    AddTree(region, seed, lure, landmark.Position, shape, 0x20000 + i, candidates);
                }
            }
        }

        private static void AddTree(RegionData region, int seed, bool[] lure, Vector3 foot, RavenPerch.TreeShape shape, int index,
            List<Candidate> candidates)
        {
            // The seats are on the branches from about half the height up (RavenTreeSeats), the crown is their centre.
            float crown = shape.TreeHeight * 0.72f;
            if (crown < LowestSeat)
            {
                return;
            }

            uint hash = MazeHash.Hash(seed, region.Coordinates.x, region.Coordinates.y, index);
            float seatHeight = Mathf.Max(LowestSeat, shape.TreeHeight * 0.5f);
            float weight = LureTree * HeightWeight(seatHeight) * (IsNearPrey(region, lure, foot) ? LureNearPrey : 1f);
            float angle = (hash >> 8) % 360u * Mathf.Deg2Rad;
            var lookOut = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            long id = MakeId(region.Coordinates, 1, index);
            var perch = new RavenPerch(id, region.Coordinates, RavenPerchKind.Tree, foot, Vector3.Cross(Vector3.up, lookOut), lookOut, 0f, weight, hash)
            {
                Height = seatHeight,
                Tree = shape,
            };
            candidates.Add(new Candidate { Perch = perch, Key = Key(hash, weight) });
        }

        // ---- Towers ----

        private static void AddTowers(RegionData region, int seed, IReadOnlyList<Landmark> landmarks, List<Candidate> candidates)
        {
            if (landmarks == null)
            {
                return;
            }

            for (int i = 0; i < landmarks.Count; i++)
            {
                Landmark tower = landmarks[i];
                if (tower.Kind != LandmarkKind.Tower)
                {
                    continue;
                }

                uint hash = MazeHash.Hash(seed, region.Coordinates.x, region.Coordinates.y, 0x30000 + i);
                // One side of the crown walk, between the corner merlons.
                int side = (int)(hash % 4u);
                var lookOut = new Vector3(side == 0 ? 1f : side == 1 ? -1f : 0f, 0f, side == 2 ? 1f : side == 3 ? -1f : 0f);
                float outer = tower.Width * 0.5f + TowerCrownOverhang;
                Vector3 centre = tower.Position + lookOut * (outer - 0.3f);
                centre.y = tower.Height - TowerMerlonHeight;
                long id = MakeId(region.Coordinates, 2, i);
                var perch = new RavenPerch(id, region.Coordinates, RavenPerchKind.Tower, centre, Vector3.Cross(Vector3.up, lookOut), lookOut,
                    Mathf.Max(0.4f, outer - TowerMerlonSize - 0.2f), LureTower, hash)
                {
                    Height = centre.y,
                };
                candidates.Add(new Candidate { Perch = perch, Key = Key(hash, LureTower) });
            }
        }

        // The crown of a whole tower as Maze/Landmarks/TowerMeshBuilder builds it.
        private const float TowerCrownOverhang = 0.45f;
        private const float TowerMerlonHeight = 1f;
        private const float TowerMerlonSize = 1f;

        // ---- Low props ----

        // Kind, lowest top and longest half length the birds spread over, metres. The prop's box
        // is taken as its shape, so only rounded or flat-topped things are listed.
        private static bool PropRule(PropKind kind, out float minTop, out float maxHalf, out float weight)
        {
            minTop = MinHeight;
            maxHalf = 0.5f;
            weight = 1f;
            switch (kind)
            {
                case PropKind.Statue:
                    minTop = 2.4f;
                    maxHalf = 0.28f;
                    weight = 3f;
                    return true;
                case PropKind.Boulder:
                case PropKind.BoulderSmall:
                    maxHalf = 0.3f;
                    return true;
                case PropKind.BoulderLong:
                    maxHalf = 0.8f;
                    return true;
                case PropKind.DeadTrunk:
                    minTop = 1.6f;
                    maxHalf = 0.12f;
                    weight = 2f;
                    return true;
                case PropKind.FallenTrunk:
                    minTop = MinHeight;
                    maxHalf = 1.3f;
                    weight = 1.5f;
                    return true;
                case PropKind.RootMass:
                    minTop = 1.2f;
                    maxHalf = 0.9f;
                    return true;
                default:
                    return false;
            }
        }

        private static void AddProps(RegionData region, int seed, bool[] lure, IReadOnlyList<PropPlacement> props, List<Candidate> candidates)
        {
            if (props == null)
            {
                return;
            }

            for (int i = 0; i < props.Count; i++)
            {
                PropPlacement prop = props[i];
                if (!PropRule(prop.Kind, out float minTop, out float maxHalf, out float kindWeight))
                {
                    continue;
                }

                // Size is (x, height, z) in the prop's own frame; the base is at Position.
                float top = prop.Top - prop.Position.y;
                if (top < minTop || top > LowHeight)
                {
                    continue;
                }

                bool alongX = prop.Size.x >= prop.Size.z;
                Vector3 along = prop.Rotation * (alongX ? Vector3.right : Vector3.forward);
                along.y = 0f;
                if (along.sqrMagnitude < 0.01f)
                {
                    continue;
                }

                along.Normalize();
                float half = Mathf.Min(maxHalf, (alongX ? prop.Size.x : prop.Size.z) * 0.3f);
                uint hash = MazeHash.Hash(seed, region.Coordinates.x, region.Coordinates.y, 0x40000 + i);
                Vector3 across = Vector3.Cross(Vector3.up, along) * ((hash & 1u) == 0 ? 1f : -1f);
                Vector3 centre = prop.Position;
                centre.y = prop.Top;
                float weight = LowWeight * kindWeight * (IsNearPrey(region, lure, prop.Position) ? LureNearPrey : 1f);
                long id = MakeId(region.Coordinates, 3, i);
                var perch = new RavenPerch(id, region.Coordinates, RavenPerchKind.Prop, centre, along, across, half, weight, hash)
                {
                    Height = top,
                };
                candidates.Add(new Candidate { Perch = perch, Key = Key(hash, weight) });
            }
        }

        // ---- Ids ----

        /// <summary>A stable id in the layout of <c>WorldSpot.Id</c>: region, kind 9, then the perch's group and index.</summary>
        public static long MakeId(Vector2Int region, int group, int index)
        {
            return ((long)(region.x & 0xFFFFF) << 44)
                | ((long)(region.y & 0xFFFFF) << 24)
                | ((long)SpotKind << 20)
                | (uint)(((group & 0x3) << 18) | (index & 0x3FFFF));
        }

        private static float Key(uint hash, float weight)
        {
            float u = ((hash >> 8) + 1u) / 16777218f;
            return Mathf.Pow(u, 1f / Mathf.Max(0.01f, weight));
        }
    }
}
