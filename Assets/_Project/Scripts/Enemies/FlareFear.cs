using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>What a Lost does about the flares near it this frame (see <see cref="FlareFear.DecideLost"/>).</summary>
    public struct LostFlareStep
    {
        /// <summary>A flare changes the move: the brain follows <see cref="Goal"/> instead of the state machine.</summary>
        public bool Engaged;

        /// <summary>It stands in the light and runs out of it.</summary>
        public bool Flee;

        /// <summary>Where to walk: out of the light, or the edge of the light nearest its goal.</summary>
        public Vector3 Goal;

        /// <summary>The next stretch of its path runs into the light: it stops at the edge and waits.</summary>
        public bool Hold;

        /// <summary>The flare that decided it.</summary>
        public Vector3 Flare;

        /// <summary>Index of that flare in the list given to <see cref="FlareFear.DecideLost"/>, or -1.</summary>
        public int FlareIndex;

        /// <summary>The goal itself lies in the light: no way round leads there.</summary>
        public bool GoalLit;
    }

    /// <summary>A way round the light: a point outside it and the walk through it to the goal.</summary>
    public struct DetourOption
    {
        public Vector3 Point;

        /// <summary>Walking length from the Lost through <see cref="Point"/> to the goal, metres.</summary>
        public float Length;

        /// <summary>Both legs are complete paths and neither passes through the light.</summary>
        public bool Clear;
    }

    /// <summary>
    /// How enemies take a burning flare (DESIGN 4.3), from <see cref="WorldFlares"/>: the Lost never
    /// step into its light, not even in a chase; they run out of it, stop at its edge and wait
    /// there, and go no further after a player who stands in it. Hunters see the red glow over
    /// the walls from far off and come to search around it. Plain C#, no physics or navigation.
    /// </summary>
    public static class FlareFear
    {
        /// <summary>
        /// The Lost will not stand where the light of a flare is stronger than this
        /// (<see cref="WorldFlares.LightAt"/>): about 14 m around a 24 m flare.
        /// </summary>
        public const float LostLightLimit = 0.42f;

        /// <summary>How far outside the edge of the light a Lost waits, metres.</summary>
        public const float EdgeMargin = 1.5f;

        /// <summary>How far past the edge a Lost caught in the light runs, metres.</summary>
        public const float FleeMargin = 5f;

        /// <summary>Points of a way round lie this far outside the edge of the light, metres.</summary>
        public const float DetourMargin = 2.5f;

        /// <summary>Points tried round a flare for a way round.</summary>
        public const int DetourPoints = 8;

        /// <summary>With no way round, a Lost backs off this far past the edge and waits for the flare to die, metres.</summary>
        public const float RetreatMargin = 8f;

        /// <summary>Hunters this far off see the glow and come to look, metres.</summary>
        public const float HunterSight = 170f;

        /// <summary>A hunter is drawn to a flare again at most this often, seconds.</summary>
        public const float HunterRecall = 12f;

        /// <summary>A hunter already searching closer than this to a flare is left to its search, metres.</summary>
        public const float HunterSearchingNear = 20f;

        /// <summary>Radius around a flare the Lost keep out of, metres (planar).</summary>
        public static float KeepOut(in BurningFlare flare)
        {
            return Mathf.Max(0f, flare.LightRadius) * (1f - LostLightLimit);
        }

        /// <summary>
        /// Whether <paramref name="point"/> lies within <paramref name="margin"/> metres of the light
        /// the Lost keep out of; <paramref name="index"/> is the flare whose light it is.
        /// </summary>
        public static bool InLight(Vector3 point, IReadOnlyList<BurningFlare> flares, float margin, out int index)
        {
            index = -1;
            float deepest = float.PositiveInfinity;
            for (int i = 0; i < flares.Count; i++)
            {
                float reach = KeepOut(flares[i]) + margin;
                float distance = Planar(point - flares[i].Position).magnitude;
                if (distance < reach && distance - reach < deepest)
                {
                    deepest = distance - reach;
                    index = i;
                }
            }

            return index >= 0;
        }

        /// <summary>Whether the straight stretch from <paramref name="from"/> to <paramref name="to"/> passes through the light.</summary>
        public static bool Crosses(Vector3 from, Vector3 to, IReadOnlyList<BurningFlare> flares, out int index)
        {
            Vector3 a = Planar(from);
            Vector3 b = Planar(to);
            for (int i = 0; i < flares.Count; i++)
            {
                Vector3 centre = Planar(flares[i].Position);
                float radius = KeepOut(flares[i]);
                Vector3 ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(centre - a, ab) / ab.sqrMagnitude) : 0f;
                if ((a + ab * t - centre).sqrMagnitude < radius * radius)
                {
                    index = i;
                    return true;
                }
            }

            index = -1;
            return false;
        }

        /// <summary>A point <paramref name="radius"/> metres from the flare, on the side of <paramref name="from"/>.</summary>
        public static Vector3 Edge(Vector3 flare, Vector3 from, float radius)
        {
            Vector3 away = Planar(from - flare);
            if (away.sqrMagnitude < 1e-4f)
            {
                away = Vector3.forward;
            }

            Vector3 point = flare + away.normalized * radius;
            point.y = from.y;
            return point;
        }

        /// <summary>
        /// What a Lost standing at <paramref name="position"/> does about the flares: run out of the
        /// light, walk to the edge instead of a <paramref name="goal"/> inside it, or stop because
        /// the next stretch of its path (to <paramref name="steering"/>) leads in.
        /// </summary>
        public static LostFlareStep DecideLost(Vector3 position, Vector3 goal, Vector3 steering, IReadOnlyList<BurningFlare> flares)
        {
            var step = new LostFlareStep { Goal = goal, FlareIndex = -1 };
            if (flares == null || flares.Count == 0)
            {
                return step;
            }

            if (InLight(position, flares, 0f, out int inside))
            {
                BurningFlare flare = flares[inside];
                step.Engaged = true;
                step.Flee = true;
                step.Flare = flare.Position;
                step.FlareIndex = inside;
                step.Goal = Edge(flare.Position, position, KeepOut(flare) + FleeMargin);
                return step;
            }

            if (InLight(goal, flares, EdgeMargin, out int lit))
            {
                BurningFlare flare = flares[lit];
                step.Engaged = true;
                step.GoalLit = true;
                step.Flare = flare.Position;
                step.FlareIndex = lit;
                step.Goal = Edge(flare.Position, position, KeepOut(flare) + EdgeMargin);
            }

            if (Crosses(position, steering, flares, out int crossed))
            {
                step.Engaged = true;
                step.Hold = true;
                if (step.FlareIndex < 0)
                {
                    step.Flare = flares[crossed].Position;
                    step.FlareIndex = crossed;
                }
            }

            return step;
        }

        /// <summary>
        /// <paramref name="count"/> points evenly round a flare, <paramref name="radius"/> metres out,
        /// at the height of <paramref name="from"/>, the first one on its side.
        /// </summary>
        public static void RingPoints(Vector3 flare, Vector3 from, float radius, int count, List<Vector3> into)
        {
            into.Clear();
            Vector3 away = Planar(from - flare);
            float start = away.sqrMagnitude > 1e-4f ? Mathf.Atan2(away.z, away.x) : 0f;
            for (int i = 0; i < count; i++)
            {
                float angle = start + i * Mathf.PI * 2f / Mathf.Max(1, count);
                into.Add(new Vector3(flare.x + Mathf.Cos(angle) * radius, from.y, flare.z + Mathf.Sin(angle) * radius));
            }
        }

        /// <summary>Whether a path (its first <paramref name="count"/> corners) keeps out of the light all the way.</summary>
        public static bool PathClear(Vector3[] corners, int count, IReadOnlyList<BurningFlare> flares)
        {
            for (int i = 1; i < count; i++)
            {
                if (Crosses(corners[i - 1], corners[i], flares, out _))
                {
                    return false;
                }
            }

            return count > 0 && !InLight(corners[count - 1], flares, 0f, out _);
        }

        /// <summary>Walking length of a path's first <paramref name="count"/> corners, metres.</summary>
        public static float PathLength(Vector3[] corners, int count)
        {
            float length = 0f;
            for (int i = 1; i < count; i++)
            {
                length += Vector3.Distance(corners[i - 1], corners[i]);
            }

            return length;
        }

        /// <summary>The shortest clear way round, or -1 when there is none.</summary>
        public static int PickDetour(IReadOnlyList<DetourOption> options)
        {
            int best = -1;
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i].Clear && (best < 0 || options[i].Length < options[best].Length))
                {
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Where a Lost with no way round waits for the flare to die: back on its own side, out of the light.</summary>
        public static Vector3 RetreatPoint(in BurningFlare flare, Vector3 from)
        {
            return Edge(flare.Position, from, KeepOut(flare) + RetreatMargin);
        }

        /// <summary>The nearest flare a hunter at <paramref name="position"/> sees the glow of, if any.</summary>
        public static bool HunterDrawnTo(Vector3 position, IReadOnlyList<BurningFlare> flares, out Vector3 flare)
        {
            flare = default;
            float best = HunterSight * HunterSight;
            bool found = false;
            for (int i = 0; i < flares.Count; i++)
            {
                float distance = (flares[i].Position - position).sqrMagnitude;
                if (distance <= best)
                {
                    best = distance;
                    flare = flares[i].Position;
                    found = true;
                }
            }

            return found;
        }

        private static Vector3 Planar(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
