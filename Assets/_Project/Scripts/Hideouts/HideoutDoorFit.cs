using UnityEngine;

namespace LabyrinthOfEndless.Hideouts
{
    /// <summary>
    /// Where the door leaf hangs in a hideout doorway. The door root stands on the floor in the
    /// middle of the opening, halfway through the wall, with +Z pointing out of the room and +X to
    /// the right. The hinge sits on the right jamb, a little outward of mid-wall, so the whole
    /// inward swing stays inside the wall's tunnel. The model's leaf extends from its pivot toward
    /// local -X (the FBX import mirrors Blender's +X); it is stretched slightly to fill the opening.
    /// </summary>
    public static class HideoutDoorFit
    {
        /// <summary>Gap between the closed leaf and each jamb.</summary>
        public const float SideGap = 0.02f;

        /// <summary>How far the hinge axis stands inside the opening, so the open leaf clears the jamb.</summary>
        public const float HingeInset = 0.045f;

        public const float TopGap = 0.04f;
        public const float BottomGap = 0.02f;

        /// <summary>The closed leaf stands this far outward of mid-wall.</summary>
        public const float LeafDepth = 0.3f;

        /// <summary>Fully open, the leaf lies along the right jamb, pointing into the room.</summary>
        public const float OpenDegrees = 88f;

        /// <summary>The hinge axis in door-root space.</summary>
        public static Vector3 HingeLocal(float width)
        {
            return new Vector3(width * 0.5f - HingeInset, 0f, LeafDepth);
        }

        /// <summary>Local position and scale, under the hinge, that make the leaf mesh fill the opening.</summary>
        public static void FitLeaf(float width, float height, Bounds leaf, out Vector3 localPosition, out Vector3 localScale)
        {
            float targetWidth = Mathf.Max(0.1f, width - 2f * SideGap);
            float targetHeight = Mathf.Max(0.1f, height - TopGap - BottomGap);
            float sx = leaf.size.x > 0.001f ? targetWidth / leaf.size.x : 1f;
            float sy = leaf.size.y > 0.001f ? targetHeight / leaf.size.y : 1f;
            float nearEdge = HingeInset - SideGap;
            localScale = new Vector3(sx, sy, 1f);
            localPosition = new Vector3(nearEdge - leaf.max.x * sx, BottomGap - leaf.min.y * sy, 0f);
        }

        /// <summary>Rotation of the hinge for an opening amount from 0 (closed) to 1 (open). Swings into the room.</summary>
        public static Quaternion Swing(float amount)
        {
            return Quaternion.Euler(0f, -OpenDegrees * Mathf.Clamp01(amount), 0f);
        }

        /// <summary>
        /// True when a ray (in door-root space) crosses the doorway at the closed leaf's plane within
        /// <paramref name="range"/>; <paramref name="distance"/> is how far along the ray.
        /// </summary>
        public static bool AimsAtOpening(Vector3 origin, Vector3 direction, float width, float height, float range, out float distance)
        {
            distance = 0f;
            if (Mathf.Abs(direction.z) < 0.0001f)
            {
                return false;
            }

            distance = (LeafDepth - origin.z) / direction.z;
            if (distance < 0f || distance > range)
            {
                return false;
            }

            Vector3 point = origin + direction * distance;
            return Mathf.Abs(point.x) < width * 0.5f && point.y > 0f && point.y < height;
        }

        /// <summary>A point given in leaf-mesh space, in door-root space, for the given opening amount.</summary>
        public static Vector3 LeafPoint(float width, float height, Bounds leaf, Vector3 meshPoint, float amount)
        {
            FitLeaf(width, height, leaf, out Vector3 position, out Vector3 scale);
            Vector3 underHinge = position + Vector3.Scale(scale, meshPoint);
            return HingeLocal(width) + Swing(amount) * underHinge;
        }
    }
}
