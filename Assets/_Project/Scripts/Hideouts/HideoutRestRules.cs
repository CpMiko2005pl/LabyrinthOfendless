using UnityEngine;

namespace LabyrinthOfEndless.Hideouts
{
    /// <summary>When a rest in a barred hideout is allowed, and what it gives back.</summary>
    public static class HideoutRestRules
    {
        public const float HoldSeconds = 1.4f;
        public const float HealAmount = 18f;
        public const float InsideDistance = 3.4f;

        /// <summary>
        /// The player is in the room: close to the door and on the side opposite
        /// <paramref name="outward"/> (the direction out of the room).
        /// </summary>
        public static bool IsInside(Vector3 doorPosition, Vector3 outward, Vector3 feet)
        {
            Vector3 to = feet - doorPosition;
            to.y = 0f;
            Vector3 flat = outward;
            flat.y = 0f;
            if (to.sqrMagnitude > InsideDistance * InsideDistance || flat.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            return Vector3.Dot(to, flat.normalized) < -0.2f;
        }
    }
}
