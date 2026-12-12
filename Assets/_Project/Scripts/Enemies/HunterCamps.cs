using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// Which enemy spots of the loaded area can take a hunting pair, best first. Spots beside a lit
    /// campfire come first (nearest first), then the remaining spots from the farthest, so the Lost
    /// keep the near spread. Spots closer than <see cref="MinPlayerDistance"/> to the player are
    /// left out. Pure logic: the caller still checks the camera, the NavMesh and reservations.
    /// </summary>
    public static class HunterCamps
    {
        /// <summary>Pairs never appear closer than this to the player.</summary>
        public const float MinPlayerDistance = 48f;

        /// <summary>A spot this close to a lit fire camps at the fire.</summary>
        public const float FireReach = 16f;

        /// <summary>The Lost do not start this close to a living hunter.</summary>
        public const float LostKeepAway = 14f;

        /// <summary>Fills <paramref name="into"/> with spot indices in the order to try them.</summary>
        public static void Order(IReadOnlyList<Vector3> spots, IReadOnlyList<Vector3> fires, Vector3 player, List<int> into)
        {
            into.Clear();
            float minSqr = MinPlayerDistance * MinPlayerDistance;
            for (int i = 0; i < spots.Count; i++)
            {
                if (Flat(spots[i] - player) >= minSqr && NearestFire(spots[i], fires, out _))
                {
                    into.Add(i);
                }
            }

            for (int i = spots.Count - 1; i >= 0; i--)
            {
                if (Flat(spots[i] - player) >= minSqr && !NearestFire(spots[i], fires, out _))
                {
                    into.Add(i);
                }
            }
        }

        /// <summary>Where a pair at this spot gathers: the nearest lit fire within reach, else the spot.</summary>
        public static Vector3 CampAt(Vector3 spot, IReadOnlyList<Vector3> fires)
        {
            return NearestFire(spot, fires, out Vector3 fire) ? fire : spot;
        }

        /// <summary>True when any of <paramref name="others"/> lies within <paramref name="radius"/> on the ground plane.</summary>
        public static bool NearAny(Vector3 point, IReadOnlyList<Vector3> others, float radius)
        {
            float sqr = radius * radius;
            for (int i = 0; i < others.Count; i++)
            {
                if (Flat(others[i] - point) < sqr)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool NearestFire(Vector3 spot, IReadOnlyList<Vector3> fires, out Vector3 nearest)
        {
            nearest = spot;
            float best = FireReach * FireReach;
            bool found = false;
            for (int i = 0; i < fires.Count; i++)
            {
                float d = Flat(fires[i] - spot);
                if (d <= best)
                {
                    best = d;
                    nearest = fires[i];
                    found = true;
                }
            }

            return found;
        }

        private static float Flat(Vector3 v)
        {
            return v.x * v.x + v.z * v.z;
        }
    }
}
