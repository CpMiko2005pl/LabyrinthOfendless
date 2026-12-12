using LabyrinthOfEndless.Enemies;
using UnityEngine;

namespace LabyrinthOfEndless.Captives
{
    /// <summary>How a helper draws the hunters off, once.</summary>
    public enum LureKind
    {
        /// <summary>Runs off away from the player, shouting, so they come after it.</summary>
        Shout,

        /// <summary>Throws a stone past the hunters, away from the player.</summary>
        Stone,
    }

    /// <summary>The small decisions of a freed prisoner, kept apart so they can be tested.</summary>
    public static class CaptiveChoices
    {
        /// <summary>A hunter in one of these states is after someone; a helper draws it off.</summary>
        public static bool IsHunting(EnemyState state)
        {
            return state == EnemyState.Investigate || state == EnemyState.Chase || state == EnemyState.Attack
                || state == EnemyState.Search || state == EnemyState.Track;
        }

        public static LureKind PickLure(int seed)
        {
            return (seed & 0x100) == 0 ? LureKind.Shout : LureKind.Stone;
        }

        /// <summary>
        /// Where a helper throws: beside the hunter and a little past it, on the side the player is
        /// not, so the hunter walks away from the player and never past them.
        /// </summary>
        public static Vector3 StoneTarget(Vector3 hunter, Vector3 player, float sideways, float beyond)
        {
            Vector3 toPlayer = player - hunter;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 0.01f)
            {
                toPlayer = Vector3.forward;
            }

            toPlayer.Normalize();
            var side = new Vector3(toPlayer.z, 0f, -toPlayer.x);
            return hunter + side * sideways - toPlayer * beyond;
        }

        /// <summary>
        /// Elevation (radians) of the high arc that carries a throw <paramref name="distance"/> metres
        /// on the level at <paramref name="speed"/> m/s: high enough to clear the walls of the maze.
        /// The steepest useful arc when the target is out of reach.
        /// </summary>
        public static float HighArc(float distance, float speed, float gravity = 9.81f)
        {
            float reach = speed * speed / gravity;
            float s = Mathf.Clamp01(distance / reach);
            return Mathf.PI * 0.5f - 0.5f * Mathf.Asin(s);
        }

        /// <summary>The velocity of that throw toward <paramref name="target"/>.</summary>
        public static Vector3 ThrowVelocity(Vector3 from, Vector3 target, float speed, out float flightSeconds, float gravity = 9.81f)
        {
            Vector3 flat = target - from;
            flat.y = 0f;
            float distance = flat.magnitude;
            Vector3 direction = distance > 0.01f ? flat / distance : Vector3.forward;
            float angle = HighArc(distance, speed, gravity);
            flightSeconds = 2f * speed * Mathf.Sin(angle) / gravity;
            return direction * (speed * Mathf.Cos(angle)) + Vector3.up * (speed * Mathf.Sin(angle));
        }

        /// <summary>Deeper into the labyrinth is toward +Z: region rows count the gates toward the Beacon.</summary>
        public static Vector3 FleeHeading(float turnDegrees)
        {
            return Quaternion.Euler(0f, turnDegrees, 0f) * Vector3.forward;
        }
    }
}
