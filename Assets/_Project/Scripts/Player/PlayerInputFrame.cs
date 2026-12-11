using UnityEngine;

namespace LabyrinthOfEndless.Player
{
    /// <summary>What the player asks for in one frame, independent of the device it came from.</summary>
    public struct PlayerInputFrame
    {
        /// <summary>Planar movement: x strafes right, y walks forward. Length at most 1.</summary>
        public Vector2 Move;

        /// <summary>Rotation asked for this frame, in degrees: x turns right, y looks up.</summary>
        public Vector2 LookDegrees;

        public bool SprintHeld;

        public bool CrouchHeld;

        /// <summary>True only in the frame the crouch key went down.</summary>
        public bool CrouchPressed;

        /// <summary>True only in the frame the jump key went down.</summary>
        public bool JumpPressed;
    }
}
