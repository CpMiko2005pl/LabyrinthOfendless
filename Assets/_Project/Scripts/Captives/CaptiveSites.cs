using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Captives
{
    /// <summary>
    /// Where the hunters keep their prisoners: a cage beside about every third lit camp fire,
    /// from region depth <see cref="MinDepth"/> on. The cage stands three to five metres from the
    /// fire with its door toward it, on open floor of the fire's chamber: clear of every prop of
    /// the dressing, of the chamber's walls and doorways, and of the spots where enemies start.
    /// A pure function of the generated region, so every visit and every machine gets the same.
    /// </summary>
    public static class CaptiveSites
    {
        /// <summary>The kind field of the spot id (0 enemies, 1 loot, 2 hideouts, 3 notes, 4 bell lines, 9 raven perches).</summary>
        public const int SpotKind = 8;

        /// <summary>No cages in the first regions (y is the depth: how many gates toward the Beacon).</summary>
        public const int MinDepth = 2;

        /// <summary>Share of lit camp fires that have a cage.</summary>
        public const float Chance = 1f / 3f;

        /// <summary>Outer size of the cage on the ground, metres: across the door, front to back.</summary>
        public static readonly Vector2 CageSize = new Vector2(1.76f, 1.7f);

        /// <summary>Room kept free in front of the door, for the door to swing and the player to stand.</summary>
        public const float Apron = 1.2f;

        /// <summary>Nearest and farthest distance from the fire to the middle of the cage.</summary>
        public const float NearFire = 3.1f;
        public const float FarFire = 5.2f;

        /// <summary>Gap kept to every prop of the dressing.</summary>
        public const float PropClearance = 0.3f;

        /// <summary>Gap kept to the chamber's walls.</summary>
        public const float WallClearance = 0.4f;

        /// <summary>A doorway of the chamber keeps this much open floor around its middle.</summary>
        public const float DoorwayClearance = 3.2f;

        /// <summary>An enemy start spot keeps this much floor around it.</summary>
        public const float SpawnClearance = 1.2f;

        private const int Salt = 0x43414745; // "CAGE"
        private const int Rings = 3;
        private const int Angles = 16;

        /// <summary>The cages of one region, in the order of its props.</summary>
        public static List<CaptiveSite> Plan(RegionBundle bundle)
        {
            return bundle == null || bundle.Dressing == null
                ? new List<CaptiveSite>()
                : Plan(bundle.Region, bundle.Dressing.Props);
        }

        public static List<CaptiveSite> Plan(RegionData region, IReadOnlyList<PropPlacement> props)
        {
            var sites = new List<CaptiveSite>();
            if (region == null || props == null || region.Coordinates.y < MinDepth)
            {
                return sites;
            }

            int seed = MazeHash.Combine(region.Seed, Salt);
            var nodes = new HashSet<Vector2Int>();
            for (int i = 0; i < props.Count; i++)
            {
                PropPlacement fire = props[i];
                if (!IsCampFire(region, fire))
                {
                    continue;
                }

                var node = new Vector2Int(MazeMetrics.WorldToNode(fire.Position.x), MazeMetrics.WorldToNode(fire.Position.z));
                if (!nodes.Add(node) || MazeHash.Value01(seed, node.x, node.y) >= Chance)
                {
                    continue;
                }

                if (TryPlace(region, props, fire, seed, node, out Vector3 position, out float yaw))
                {
                    sites.Add(new CaptiveSite(IdOf(region, node), region.Coordinates, node, fire.Position, position, yaw,
                        FateOf(seed, node), MazeHash.Value01(seed, node.x, node.y, 3) < 0.5f ? CaptivePose.Crouched : CaptivePose.AtBars,
                        (int)MazeHash.Hash(seed, node.x, node.y, 4)));
                }
            }

            return sites;
        }

        /// <summary>A burning fire pit of a chamber: where a hunters' camp is.</summary>
        public static bool IsCampFire(RegionData region, PropPlacement prop)
        {
            return prop.Kind == PropKind.FirePit && prop.Lit && prop.Chamber >= 0 && prop.Chamber < region.Chambers.Count;
        }

        /// <summary>About four in ten prisoners help, three run off, three rob the one who freed them.</summary>
        public static CaptiveFate FateOf(int seed, Vector2Int node)
        {
            float roll = MazeHash.Value01(seed, node.x, node.y, 2);
            return roll < 0.4f ? CaptiveFate.Helps : roll < 0.7f ? CaptiveFate.Flees : CaptiveFate.Robs;
        }

        /// <summary>
        /// The cage's identity. A region rebuilt by the Shift (<see cref="RegionData.Version"/>) has
        /// new cages, never the old ones' state; version 0 keeps the plain id.
        /// </summary>
        public static long IdOf(RegionData region, Vector2Int node)
        {
            int index = node.y * region.NodesX + node.x;
            long id = ((long)(region.Coordinates.x & 0xFFFFF) << 44)
                | ((long)(region.Coordinates.y & 0xFFFFF) << 24)
                | ((long)SpotKind << 20)
                | (uint)(index & 0xFFFFF);
            return WorldLayout.VersionedId(id, region.Version);
        }

        /// <summary>The ground the cage and the free floor before its door cover, in region metres.</summary>
        public static PropFootprint Footprint(Vector3 position, float yaw)
        {
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 centre = position + rotation * new Vector3(0f, 1f, Apron * 0.5f);
            return PropFootprint.FromBox(centre, rotation, new Vector3(CageSize.x, 2f, CageSize.y + Apron));
        }

        // Rings round the fire, the angles in an order of their own for every fire; the first
        // place that fits wins.
        private static bool TryPlace(RegionData region, IReadOnlyList<PropPlacement> props, PropPlacement fire, int seed,
            Vector2Int node, out Vector3 position, out float yaw)
        {
            Chamber chamber = region.Chambers[fire.Chamber];
            Vector3 min = chamber.WorldMin;
            Vector3 max = chamber.WorldMax;
            var floorMin = new Vector2(min.x + WallClearance, min.z + WallClearance);
            var floorMax = new Vector2(max.x - WallClearance, max.z - WallClearance);
            float start = MazeHash.Value01(seed, node.x, node.y, 5) * 360f;
            for (int ring = 0; ring < Rings; ring++)
            {
                float distance = Mathf.Lerp(NearFire, FarFire, ring / (float)(Rings - 1));
                for (int a = 0; a < Angles; a++)
                {
                    // Every other try from the opposite side, so a crowded half is left quickly.
                    float angle = start + (a % 2 == 0 ? a / 2 : Angles / 2 + a / 2) * (360f / Angles);
                    var direction = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), 0f, Mathf.Cos(angle * Mathf.Deg2Rad));
                    position = new Vector3(fire.Position.x, 0f, fire.Position.z) + direction * distance;
                    // The door faces the fire.
                    yaw = Mathf.Atan2(-direction.x, -direction.z) * Mathf.Rad2Deg;
                    if (Fits(region, chamber, props, Footprint(position, yaw), floorMin, floorMax))
                    {
                        return true;
                    }
                }
            }

            position = default;
            yaw = 0f;
            return false;
        }

        private static bool Fits(RegionData region, Chamber chamber, IReadOnlyList<PropPlacement> props, PropFootprint footprint,
            Vector2 floorMin, Vector2 floorMax)
        {
            if (!footprint.IsInside(floorMin, floorMax))
            {
                return false;
            }

            float reach = footprint.BoundingRadius + PropClearance;
            for (int i = 0; i < props.Count; i++)
            {
                PropFootprint other = props[i].Footprint;
                if ((other.Center - footprint.Center).sqrMagnitude < Square(reach + other.BoundingRadius)
                    && other.Overlaps(footprint, PropClearance * 0.5f))
                {
                    return false;
                }
            }

            IReadOnlyList<MazeDoor> doors = chamber.Doors;
            for (int i = 0; i < doors.Count; i++)
            {
                Vector2Int tile = doors[i].Tile;
                var middle = new Vector2(MazeMetrics.TileCenter(tile.x), MazeMetrics.TileCenter(tile.y));
                if (footprint.DistanceTo(middle) < DoorwayClearance)
                {
                    return false;
                }
            }

            IReadOnlyList<Vector2Int> spawns = region.EnemySpawnNodes;
            for (int i = 0; i < spawns.Count; i++)
            {
                if (!chamber.Contains(spawns[i]))
                {
                    continue;
                }

                Vector3 spot = region.GetNodeCenter(spawns[i]);
                if (footprint.DistanceTo(new Vector2(spot.x, spot.z)) < SpawnClearance)
                {
                    return false;
                }
            }

            return true;
        }

        private static float Square(float value)
        {
            return value * value;
        }
    }
}
