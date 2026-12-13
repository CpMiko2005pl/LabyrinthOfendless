using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// One person in the game as the world sees them: where they stand and look, and whether
    /// they are alive. The local player has a camera, input and a HUD; a remote one (co-op,
    /// <c>docs/multiplayer.md</c>) is only a body that the network moves. World systems
    /// (streaming, enemies, traps, Ono, ravens) must treat both the same.
    /// Positions are scene positions of this computer (they follow <see cref="WorldEvents.OriginShifted"/>).
    /// </summary>
    public interface IWorldPlayer
    {
        /// <summary>Stable number of this player in the session: 0 for the host or the only player.</summary>
        int PlayerId { get; }

        /// <summary>True for the person at this computer (camera, input, HUD, sanity, dread).</summary>
        bool IsLocal { get; }

        /// <summary>False once health is gone (also while waiting to be helped up).</summary>
        bool IsAlive { get; }

        /// <summary>Feet, on the ground.</summary>
        Vector3 FeetPosition { get; }

        /// <summary>Eye point (the camera for the local player).</summary>
        Vector3 EyePosition { get; }

        /// <summary>Unit look direction.</summary>
        Vector3 LookDirection { get; }
    }
}
