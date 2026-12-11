using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// What the rest of the game may ask the generated world. The maze generator implements it
    /// and announces it through <see cref="WorldEvents"/> once geometry, colliders and the
    /// NavMesh are in place.
    /// </summary>
    public interface IWorld
    {
        /// <summary>Seed the world was generated from. The same seed gives the same world.</summary>
        int Seed { get; }

        /// <summary>Where the player wakes up: a point on the ground, at feet level.</summary>
        Vector3 PlayerSpawnPosition { get; }

        /// <summary>Initial facing of the player, looking down the first corridor.</summary>
        Quaternion PlayerSpawnRotation { get; }

        /// <summary>Horizontal unit vector pointing at the Beacon. "Further" means along it.</summary>
        Vector3 BeaconDirection { get; }

        /// <summary>
        /// Ground positions on the NavMesh where enemies may be placed, ordered from the
        /// nearest to the player spawn to the farthest. None is closer than a short walk.
        /// </summary>
        IReadOnlyList<Vector3> EnemySpawnPoints { get; }

        /// <summary>
        /// Distance travelled toward the Beacon, in metres, for a world position.
        /// Zero at the player spawn, negative behind it. The HUD shows the best value reached.
        /// </summary>
        float GetDepth(Vector3 worldPosition);
    }
}
