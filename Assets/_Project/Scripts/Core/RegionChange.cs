using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>What <see cref="WorldEvents.RegionChanged"/> reports: the player walked through a gate.</summary>
    public readonly struct RegionChange
    {
        public RegionChange(Vector2Int previous, Vector2Int current, int depth)
        {
            Previous = previous;
            Current = current;
            Depth = depth;
        }

        /// <summary>Coordinates of the region the player left.</summary>
        public Vector2Int Previous { get; }

        /// <summary>Coordinates of the region the player is in now; +Y is toward the Beacon.</summary>
        public Vector2Int Current { get; }

        /// <summary>
        /// How many regions deep the player is now: 0 in the region where they woke, +1 for
        /// every gate passed toward the Beacon. The same value as <see cref="IWorld.RegionDepth"/>.
        /// </summary>
        public int Depth { get; }

        /// <summary>True when the step led toward the Beacon.</summary>
        public bool IsOnward => Current.y > Previous.y;
    }
}
