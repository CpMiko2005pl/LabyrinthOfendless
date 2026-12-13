using System.Collections.Generic;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// Which player an enemy goes for when there are several (co-op, <c>docs/multiplayer.md</c>).
    /// Pure rules, so they can be tested without a scene. With one player every answer is that
    /// player, exactly as before.
    /// </summary>
    public static class EnemyTargeting
    {
        /// <summary>
        /// A visible player keeps the enemy's attention until another visible one is at most this
        /// fraction of its distance away: a chase does not flip between two players side by side.
        /// </summary>
        public const float SwitchFraction = 0.5f;

        /// <summary>
        /// The visible player to focus: the current one while it stays visible (unless another
        /// is much closer), otherwise the nearest visible one; -1 when nobody is visible.
        /// </summary>
        public static int PickVisible(int current, IReadOnlyList<bool> visible, IReadOnlyList<float> distance, int count)
        {
            int nearest = -1;
            float nearestDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (!visible[i] || distance[i] >= nearestDistance) continue;
                nearest = i;
                nearestDistance = distance[i];
            }

            if (nearest < 0)
            {
                return -1;
            }

            if (current >= 0 && current < count && visible[current] && current != nearest
                && nearestDistance > distance[current] * SwitchFraction)
            {
                return current;
            }

            return nearest;
        }

        /// <summary>
        /// With nobody in sight: the player the enemy was after while they live, otherwise the
        /// nearest living one; -1 when nobody lives.
        /// </summary>
        public static int PickFallback(int current, IReadOnlyList<bool> alive, IReadOnlyList<float> distance, int count)
        {
            if (current >= 0 && current < count && alive[current])
            {
                return current;
            }

            int nearest = -1;
            float nearestDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (!alive[i] || distance[i] >= nearestDistance) continue;
                nearest = i;
                nearestDistance = distance[i];
            }

            return nearest;
        }

        /// <summary>The nearest heard player (sprinting within hearing), or -1.</summary>
        public static int PickHeard(IReadOnlyList<bool> heard, IReadOnlyList<float> distance, int count)
        {
            int nearest = -1;
            float nearestDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (!heard[i] || distance[i] >= nearestDistance) continue;
                nearest = i;
                nearestDistance = distance[i];
            }

            return nearest;
        }
    }
}
