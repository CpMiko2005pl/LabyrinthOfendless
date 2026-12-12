using UnityEngine;

namespace LabyrinthOfEndless.Traps
{
    /// <summary>
    /// When a body trips a bell line, without physics: did its feet cross the line on the ground
    /// plane this frame, low enough to catch it, and was it moving carelessly.
    /// </summary>
    public static class TrapCrossing
    {
        /// <summary>Height of the line above the floor.</summary>
        public const float CordHeight = 0.22f;

        /// <summary>Feet higher than this above the line clear it (a jump).</summary>
        public const float JumpClearance = 0.08f;

        /// <summary>A crouching walker slower than this fraction of the crouch speed above it steps over with care.</summary>
        public const float CarefulSpeedFactor = 1.1f;

        /// <summary>True when the path from <paramref name="from"/> to <paramref name="to"/> crosses the line from <paramref name="a"/> to <paramref name="b"/> on the ground plane.</summary>
        public static bool Crossed(Vector3 from, Vector3 to, Vector3 a, Vector3 b)
        {
            Vector2 p = new Vector2(from.x, from.z);
            Vector2 r = new Vector2(to.x - from.x, to.z - from.z);
            Vector2 q = new Vector2(a.x, a.z);
            Vector2 s = new Vector2(b.x - a.x, b.z - a.z);
            float denominator = Cross(r, s);
            if (Mathf.Abs(denominator) < 1e-8f)
            {
                return false;
            }

            Vector2 qp = q - p;
            float t = Cross(qp, s) / denominator;
            float u = Cross(qp, r) / denominator;
            return t > 0f && t <= 1f && u >= 0f && u <= 1f;
        }

        /// <summary>True when feet at <paramref name="feetHeight"/> pass under or into a line whose floor is at <paramref name="floorHeight"/>.</summary>
        public static bool LowEnough(float feetHeight, float floorHeight)
        {
            return feetHeight <= floorHeight + CordHeight + JumpClearance;
        }

        /// <summary>The player steps over a line only crouching and slow; anything else catches it.</summary>
        public static bool Careful(bool crouching, float planarSpeed, float crouchSpeed)
        {
            return crouching && planarSpeed <= crouchSpeed * CarefulSpeedFactor;
        }

        /// <summary>Whether a line trips for a body: hunters know their own lines, nobody trips a line the player set but enemies.</summary>
        public static bool Trips(TrapOwner owner, bool isPlayer, bool isHunter)
        {
            return owner == TrapOwner.Hunters ? !isHunter : !isPlayer;
        }

        private static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }
    }
}
