using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// What the rest of the game may ask the generated world. The maze generator implements it
    /// and announces it through <see cref="WorldEvents"/> once geometry, colliders and the
    /// NavMesh are in place around the player.
    /// <para>
    /// The world has no end: it is made of regions that are loaded around the player and
    /// released behind them. Everything listed here describes the part that is loaded right
    /// now; <see cref="WorldEvents.AreaChanged"/> tells when the lists have changed.
    /// </para>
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
        /// Ground positions on the NavMesh where enemies may be placed, in the loaded part of
        /// the world, ordered from the nearest to the player to the farthest (as of the last
        /// <see cref="WorldEvents.AreaChanged"/>). None is closer to where the player entered
        /// its region than a short walk. The positions of <see cref="EnemySpots"/>.
        /// </summary>
        IReadOnlyList<Vector3> EnemySpawnPoints { get; }

        /// <summary>The same places as <see cref="EnemySpawnPoints"/>, in the same order, with their identities.</summary>
        IReadOnlyList<WorldSpot> EnemySpots { get; }

        /// <summary>Dead ends meant to hold loot, in the loaded part of the world, nearest to the player first.</summary>
        IReadOnlyList<WorldSpot> LootSpots { get; }

        /// <summary>
        /// Hideouts in the loaded part of the world, nearest to the player first (as of the last
        /// <see cref="WorldEvents.AreaChanged"/>): a few per region, at least about 110 m apart.
        /// </summary>
        IReadOnlyList<WorldHideout> Hideouts { get; }

        /// <summary>Coordinates of the region the player is in; (0, 0) is where they woke, +Y is toward the Beacon.</summary>
        Vector2Int PlayerRegion { get; }

        /// <summary>
        /// How many regions deep the player is: 0 in the region where they woke, +1 for every
        /// gate passed toward the Beacon. Grows as the player advances; danger should grow with it.
        /// </summary>
        int RegionDepth { get; }

        /// <summary>
        /// The land of the player's region (<see cref="LandMap"/>). It changes only at a gate;
        /// <see cref="WorldEvents.LandChanged"/> tells when. <see cref="LandMap.Of"/> gives the
        /// land of any other region.
        /// </summary>
        LandKind Land { get; }

        /// <summary>
        /// Distance travelled toward the Beacon, in metres, for a world position.
        /// Zero at the player spawn, negative behind it. The HUD shows the best value reached.
        /// The value does not jump when the origin shifts.
        /// </summary>
        float GetDepth(Vector3 worldPosition);
    }
}
