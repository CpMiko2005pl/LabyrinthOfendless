using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>The geometry of seeing and hearing, without physics, so it can be tested on its own.</summary>
    public static class EnemyPerception
    {
        /// <summary>
        /// True if <paramref name="target"/> lies within <paramref name="range"/> of the eye and
        /// inside a cone <paramref name="fullAngle"/> degrees wide around <paramref name="forward"/>,
        /// measured on the ground plane so looking up or down a slope does not matter.
        /// </summary>
        public static bool InSightCone(Vector3 eye, Vector3 forward, Vector3 target, float fullAngle, float range)
        {
            Vector3 toTarget = target - eye;
            if (toTarget.sqrMagnitude > range * range)
            {
                return false;
            }

            if (fullAngle >= 360f)
            {
                return true;
            }

            Vector3 flatTarget = new Vector3(toTarget.x, 0f, toTarget.z);
            Vector3 flatForward = new Vector3(forward.x, 0f, forward.z);
            if (flatTarget.sqrMagnitude < 0.0001f || flatForward.sqrMagnitude < 0.0001f)
            {
                return true;
            }

            return Vector3.Angle(flatForward, flatTarget) <= fullAngle * 0.5f;
        }

        /// <summary>
        /// True if a sound that carries <paramref name="radius"/> metres is heard
        /// <paramref name="distance"/> metres away. Behind a wall it carries only
        /// <paramref name="occludedFactor"/> of its range.
        /// </summary>
        public static bool CanHear(float distance, float radius, bool occluded, float occludedFactor)
        {
            float reach = occluded ? radius * occludedFactor : radius;
            return reach > 0f && distance <= reach;
        }

        /// <summary>True if a blow from <paramref name="attacker"/> facing <paramref name="forward"/> reaches <paramref name="target"/>.</summary>
        public static bool InReach(Vector3 attacker, Vector3 forward, Vector3 target, float reach, float halfAngle)
        {
            Vector3 toTarget = target - attacker;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > reach * reach)
            {
                return false;
            }

            forward.y = 0f;
            return toTarget.sqrMagnitude < 0.0001f || Vector3.Angle(forward, toTarget) <= halfAngle;
        }
    }
}
