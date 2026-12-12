using UnityEngine;

namespace LabyrinthOfEndless.Entity
{
    /// <summary>
    /// Ono's one rule, as pure functions: it is watched, and so frozen, only while it is inside
    /// the camera's view, not behind a wall, and close enough to be made out through the fog
    /// and the dark. In every other case it may move.
    /// </summary>
    public static class OnoSight
    {
        /// <summary>
        /// How far the player can make out the figure, metres. The fog sets the limit
        /// (<paramref name="visibilityRange"/>); the night pulls it in to
        /// <see cref="OnoTuning.UnlitSight"/> unless the flashlight is on it; a lightning flash
        /// shows it as far as the fog allows.
        /// </summary>
        public static float Range(float visibilityRange, float darkness, float lightning, bool inBeam, OnoTuning tuning)
        {
            float fog = Mathf.Max(0f, visibilityRange);
            float night = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(darkness));
            float range = Mathf.Lerp(fog, Mathf.Min(fog, tuning.UnlitSight), night);
            if (inBeam)
            {
                range = Mathf.Max(range, Mathf.Min(fog, tuning.BeamReach));
            }

            if (lightning > tuning.LightningReveal)
            {
                range = fog;
            }

            return range;
        }

        /// <summary>
        /// True while the player watches it: in view (<paramref name="inView"/>: inside the
        /// camera frustum), with a clear line to at least part of it (<paramref name="clearLine"/>)
        /// and no farther than <paramref name="sightRange"/>.
        /// </summary>
        public static bool IsWatched(bool inView, bool clearLine, float distance, float sightRange)
        {
            return inView && clearLine && distance <= sightRange;
        }

        /// <summary>
        /// True when a point lies inside a spot light's cone and range: the flashlight is on it.
        /// <paramref name="halfAngleDegrees"/> is half the spot angle.
        /// </summary>
        public static bool InCone(Vector3 origin, Vector3 forward, Vector3 point, float range, float halfAngleDegrees)
        {
            Vector3 to = point - origin;
            float distance = to.magnitude;
            if (distance > range)
            {
                return false;
            }

            if (distance < 0.001f)
            {
                return true;
            }

            return Vector3.Dot(to / distance, forward.normalized) >= Mathf.Cos(halfAngleDegrees * Mathf.Deg2Rad);
        }

        /// <summary>
        /// True when a viewport point (from <c>Camera.WorldToViewportPoint</c>) is in front of the
        /// camera and on the screen, with <paramref name="margin"/> of slack around the edges.
        /// </summary>
        public static bool OnScreen(Vector3 viewport, float margin)
        {
            return viewport.z > 0f
                && viewport.x >= -margin && viewport.x <= 1f + margin
                && viewport.y >= -margin && viewport.y <= 1f + margin;
        }
    }
}
