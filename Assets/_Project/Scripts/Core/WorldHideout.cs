using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// A hideout in the loaded part of the world: a small roofed room (about 4 × 4 m, ceiling
    /// at about 3.1 m) at the end of a corridor, with a single doorway (about 1.3 × 2.4 m)
    /// walled into its only way out. The world builds the room and the empty doorway;
    /// gameplay hangs the door leaf in it, rests and saves there.
    /// <para>
    /// <see cref="Spot"/> carries the stable identity, the region and the floor at the middle
    /// of the room. Positions are in the scene now and change when the origin shifts
    /// (<see cref="WorldEvents.OriginShifted"/>).
    /// </para>
    /// </summary>
    public readonly struct WorldHideout
    {
        public WorldHideout(WorldSpot spot, Vector3 doorPosition, Vector3 doorOutward, float doorWidth, float doorHeight, float wallThickness)
        {
            Spot = spot;
            DoorPosition = doorPosition;
            DoorOutward = doorOutward;
            DoorWidth = doorWidth;
            DoorHeight = doorHeight;
            WallThickness = wallThickness;
        }

        /// <summary>Identity, region and the floor at the middle of the room.</summary>
        public WorldSpot Spot { get; }

        /// <summary>Floor at the middle of the doorway, halfway through the wall.</summary>
        public Vector3 DoorPosition { get; }

        /// <summary>Horizontal unit vector from the room out through the doorway.</summary>
        public Vector3 DoorOutward { get; }

        /// <summary>Clear width of the doorway, metres.</summary>
        public float DoorWidth { get; }

        /// <summary>Clear height of the doorway, metres.</summary>
        public float DoorHeight { get; }

        /// <summary>Depth of the doorway through the wall, metres.</summary>
        public float WallThickness { get; }

        public WorldHideout Shifted(Vector3 offset)
        {
            var spot = new WorldSpot(Spot.Id, Spot.Region, Spot.Position + offset);
            return new WorldHideout(spot, DoorPosition + offset, DoorOutward, DoorWidth, DoorHeight, WallThickness);
        }
    }
}
