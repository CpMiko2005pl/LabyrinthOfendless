using System;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// A place in the loaded part of the world where something may be put: loot, an enemy.
    /// <see cref="Id"/> stays the same for the same place for a given world seed, however
    /// often the place is unloaded and loaded again and wherever the origin lies, so it is the
    /// key under which to remember what happened there (taken, killed).
    /// <see cref="Position"/> is where the place is in the scene right now; it changes when
    /// the origin shifts (<see cref="WorldEvents.OriginShifted"/>).
    /// </summary>
    public readonly struct WorldSpot : IEquatable<WorldSpot>
    {
        public WorldSpot(long id, Vector2Int region, Vector3 position)
        {
            Id = id;
            Region = region;
            Position = position;
        }

        /// <summary>Stable identity of the place.</summary>
        public long Id { get; }

        /// <summary>Coordinates of the region the place lies in; +Y is toward the Beacon.</summary>
        public Vector2Int Region { get; }

        /// <summary>Ground position in the scene, at feet level.</summary>
        public Vector3 Position { get; }

        public bool Equals(WorldSpot other)
        {
            return Id == other.Id;
        }

        public override bool Equals(object obj)
        {
            return obj is WorldSpot other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Id.GetHashCode();
        }
    }
}
