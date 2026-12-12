using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Lands
{
    /// <summary>
    /// Follows the land of the player's region for the world: told every region the player
    /// enters, it raises <see cref="WorldEvents.LandChanged"/> when the land is another one
    /// than before. Kept apart from the world so the rule can be tested without a scene.
    /// </summary>
    public sealed class LandTracker
    {
        public LandTracker(int worldSeed, Vector2Int region)
        {
            WorldSeed = worldSeed;
            Region = region;
            Current = LandMap.Of(worldSeed, region);
        }

        public int WorldSeed { get; }

        /// <summary>The region last entered.</summary>
        public Vector2Int Region { get; private set; }

        /// <summary>The land of <see cref="Region"/>.</summary>
        public LandKind Current { get; private set; }

        /// <summary>
        /// The player is in <paramref name="region"/> now. Returns true, after raising
        /// <see cref="WorldEvents.LandChanged"/>, when its land differs from the last one.
        /// </summary>
        public bool Enter(Vector2Int region)
        {
            Region = region;
            LandKind next = LandMap.Of(WorldSeed, region);
            if (next == Current)
            {
                return false;
            }

            LandKind previous = Current;
            Current = next;
            WorldEvents.RaiseLandChanged(previous, next);
            return true;
        }
    }
}
