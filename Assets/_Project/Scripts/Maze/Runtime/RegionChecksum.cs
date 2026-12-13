using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Landmarks;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// One number for everything that decides how a region plays (co-op, <c>docs/multiplayer.md</c>):
    /// the layout (walls, chambers, routes, gates, start, enemy, loot and hideout places), the
    /// dressing (every prop and pool), the landmarks, the standing water, its land, the world
    /// seed and the region's version. Two computers with the same seed and version must get the
    /// same number; a different one means a different game build, not a desync to live with.
    /// Computed from the generated data, never from meshes, so it does not depend on what is
    /// loaded or on the floating origin.
    /// </summary>
    public static class RegionChecksum
    {
        public static uint Of(RegionBundle bundle)
        {
            RegionData region = bundle.Region;
            ulong hash = 14695981039346656037UL;
            hash = Mix(hash, region.Checksum);
            hash = Mix(hash, bundle.Dressing.ComputeChecksum());
            hash = Mix(hash, unchecked((uint)region.WorldSeed));
            hash = Mix(hash, unchecked((uint)region.Seed));
            hash = Mix(hash, (uint)region.Version);
            hash = Mix(hash, (uint)region.Land);

            hash = Mix(hash, (uint)bundle.Landmarks.Count);
            for (int i = 0; i < bundle.Landmarks.Count; i++)
            {
                Landmark landmark = bundle.Landmarks[i];
                hash = Mix(hash, (uint)landmark.Kind);
                hash = Mix(hash, Quantise(landmark.Position.x) ^ (Quantise(landmark.Position.z) << 16));
                hash = Mix(hash, Quantise(landmark.Height) ^ (Quantise(landmark.Width) << 16));
                hash = Mix(hash, landmark.Seed);
            }

            Lands.RegionWater water = region.Water;
            if (water != null)
            {
                hash = Mix(hash, (uint)water.FloodedNodeCount);
                for (int y = 0; y < region.NodesY; y++)
                {
                    uint row = 0;
                    for (int x = 0; x < region.NodesX; x++)
                    {
                        if (water.IsFloodedNode(x, y))
                        {
                            row = row * 31u + (uint)x + 1u;
                        }
                    }

                    hash = Mix(hash, row);
                }
            }

            return unchecked((uint)(hash ^ (hash >> 32)));
        }

        /// <summary>Generates the region on its own (about 60 ms, any thread) and returns its checksum.</summary>
        public static uint Of(int worldSeed, Vector2Int coordinates, int version, RegionSettings settings = null)
        {
            return Of(RegionBundle.Generate(worldSeed, coordinates, version, settings ?? new RegionSettings()));
        }

        /// <summary>The checksum of a region the running world already holds; false when it is not generated here.</summary>
        public static bool TryLoaded(Vector2Int coordinates, out uint checksum)
        {
            checksum = 0;
            MazeWorld world = MazeWorld.Instance;
            if (world == null || world.Streamer == null)
            {
                return false;
            }

            foreach (RegionBundle bundle in world.Streamer.Bundles)
            {
                if (bundle.Coordinates == coordinates)
                {
                    checksum = Of(bundle);
                    return true;
                }
            }

            return false;
        }

        private static uint Quantise(float value)
        {
            return unchecked((uint)Mathf.RoundToInt(value * 100f)) & 0xFFFFu;
        }

        private static ulong Mix(ulong hash, ulong value)
        {
            hash = Mix(hash, unchecked((uint)value));
            return Mix(hash, unchecked((uint)(value >> 32)));
        }

        private static ulong Mix(ulong hash, uint value)
        {
            unchecked
            {
                hash ^= value;
                hash *= 1099511628211UL;
                return hash;
            }
        }
    }
}
