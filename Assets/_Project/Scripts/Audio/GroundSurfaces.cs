using System;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>
    /// Tells what the ground is at a point. The ground shader blends its layers on the GPU, so this
    /// guesses from the generator's layout instead: each kind of chamber has its own floor, and
    /// leaves gather against the corridor walls. <see cref="Override"/> can replace the guess.
    /// </summary>
    public static class GroundSurfaces
    {
        /// <summary>Leaf litter lies this far out from the foot of a corridor wall.</summary>
        public const float LeafBand = 0.6f;

        /// <summary>Asked first; return null to fall back to the guess.</summary>
        public static Func<Vector3, GroundSurface?> Override { get; set; }

        /// <summary>The surface under <paramref name="feet"/>; <paramref name="ground"/> is the collider stood on, if known.</summary>
        public static GroundSurface At(Vector3 feet, Collider ground)
        {
            GroundSurface? overridden = Override?.Invoke(feet);
            if (overridden.HasValue)
            {
                return overridden.Value;
            }

            if (ground != null && ground.gameObject.layer == GameLayers.Prop)
            {
                return GroundSurface.Stone;
            }

            if (WorldWater.IsInWater(feet)) return GroundSurface.Water;

            MazeWorld world = MazeWorld.Instance;
            // An enemy across a gate can be standing in a different region from the player.
            RegionData region = world != null ? world.Streamer?.GetBundle(world.RegionAt(feet))?.Region : null;
            return InRegion(region, feet);
        }

        public static GroundSurface InRegion(RegionData region, Vector3 feet)
        {
            if (region == null)
            {
                return GroundSurface.Stone;
            }

            // In Popielisko the ash carpet covers every floor, chambers included.
            if (region.Land == LandKind.Popielisko)
            {
                return GroundSurface.Ash;
            }

            Vector2Int tile = region.WorldToTile(feet);
            int chamber = region.GetChamberIndexAtTile(tile.x, tile.y);
            if (chamber >= 0)
            {
                return ForChamber(region.Chambers[chamber].Kind);
            }

            // Leaves gather against walls only where the land is leaf litter (the Dead Forest).
            return WorldGround.IsLeafLitter(feet) && IsNearWall(region, tile, feet) ? GroundSurface.Leaves : GroundSurface.Stone;
        }

        public static GroundSurface ForChamber(ChamberKind kind)
        {
            switch (kind)
            {
                case ChamberKind.Garden:
                    return GroundSurface.Grass;
                case ChamberKind.Cistern:
                    return GroundSurface.Mud;
                case ChamberKind.Rubble:
                case ChamberKind.Camp:
                    return GroundSurface.Gravel;
                default:
                    return GroundSurface.Stone;
            }
        }

        private static bool IsNearWall(RegionData region, Vector2Int tile, Vector3 feet)
        {
            Vector3 local = region.WorldToRegion(feet);
            return (region.IsWallTile(tile.x - 1, tile.y) && local.x - MazeMetrics.TileMin(tile.x) < LeafBand)
                || (region.IsWallTile(tile.x + 1, tile.y) && MazeMetrics.TileMax(tile.x) - local.x < LeafBand)
                || (region.IsWallTile(tile.x, tile.y - 1) && local.z - MazeMetrics.TileMin(tile.y) < LeafBand)
                || (region.IsWallTile(tile.x, tile.y + 1) && MazeMetrics.TileMax(tile.y) - local.z < LeafBand);
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Override = null;
        }
    }
}
