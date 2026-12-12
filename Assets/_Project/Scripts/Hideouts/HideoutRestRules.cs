using UnityEngine;

namespace LabyrinthOfEndless.Hideouts
{
    /// <summary>When a rest in a barred hideout is allowed, and what it gives back.</summary>
    public static class HideoutRestRules
    {
        public const float HoldSeconds = 1.4f;
        public const float HealAmount = 18f;

        /// <summary>The room starts this far behind the door's middle (half of the 2 m wall).</summary>
        public const float RoomNear = 0.3f;

        /// <summary>The far wall of the 4 x 4 m room, from the door's middle, with a little slack.</summary>
        public const float RoomFar = 5.3f;

        /// <summary>Half the room's width, with a little slack.</summary>
        public const float RoomHalfWidth = 2.3f;

        /// <summary>
        /// The player is in the room behind the door: on the side opposite <paramref name="outward"/>
        /// (the direction out of the room), within the room's depth and width. <paramref name="doorPosition"/>
        /// is the middle of the opening, halfway through the wall.
        /// </summary>
        public static bool IsInside(Vector3 doorPosition, Vector3 outward, Vector3 feet)
        {
            Vector3 to = feet - doorPosition;
            to.y = 0f;
            Vector3 flat = outward;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            flat.Normalize();
            float depth = -Vector3.Dot(to, flat);
            float side = Vector3.Dot(to, new Vector3(flat.z, 0f, -flat.x));
            return depth > RoomNear && depth < RoomFar && Mathf.Abs(side) < RoomHalfWidth;
        }
    }
}
