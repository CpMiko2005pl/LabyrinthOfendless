using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Wildlife
{
    /// <summary>
    /// When ravens take off and where they go: the pure rules, apart from the flocks that obey
    /// them, so they can be tested without a scene.
    /// </summary>
    public static class RavenRules
    {
        /// <summary>Someone walking passes under a flock this close (horizontally) and it rises, metres.</summary>
        public const float WalkTrigger = 8f;

        /// <summary>Running carries further.</summary>
        public const float SprintTrigger = 11f;

        /// <summary>Creeping crouched, one can pass closer.</summary>
        public const float CrouchTrigger = 4f;

        /// <summary>At night a roosting flock stays put unless something comes this close, moving or not.</summary>
        public const float NightTrigger = 3f;

        /// <summary>Slower than this, a body counts as standing still.</summary>
        public const float MovingSpeed = 0.6f;

        /// <summary>A noise that carries this far is a shot (the pistol carries 80 m)...</summary>
        public const float ShotRadius = 50f;

        /// <summary>...and puts up every flock within this distance.</summary>
        public const float ShotReach = 60f;

        /// <summary>A quieter noise (a stone landing, a blow) puts up flocks within this share of its radius.</summary>
        public const float NoiseShare = 0.5f;

        /// <summary>A body must be at least this far below the seats to count as passing under them, metres.</summary>
        public const float BelowMargin = 1.2f;

        /// <summary>Darkness from which the ravens roost (Atmosphere.Darkness).</summary>
        public const float NightDarkness = 0.6f;

        /// <summary>A flock rising within this distance of the player rises above the player and gives them away.</summary>
        public const float AbovePlayer = 12f;

        /// <summary>The clatter of a flock rising above the player is heard by enemies this far, metres.</summary>
        public const float AlarmRadius = 45f;

        /// <summary>Flocks circle this long before they settle again, seconds.</summary>
        public const float MinCircling = 20f;
        public const float MaxCircling = 40f;

        /// <summary>A flock that rose settles on a perch at least this far from where it rose...</summary>
        public const float MinRelocation = 35f;

        /// <summary>...and no further than this.</summary>
        public const float MaxRelocation = 140f;

        /// <summary>And not closer than this to whatever scared it.</summary>
        public const float AwayFromCause = 28f;

        /// <summary>At most this share of the flocks is away in the heaviest rain.</summary>
        public const float MaxRainAbsence = 0.7f;

        public static bool IsNight(float darkness)
        {
            return darkness >= NightDarkness;
        }

        /// <summary>
        /// How close (horizontally) a body below may come before the flock rises. Zero means it
        /// does not scare the flock at all (standing still by day).
        /// </summary>
        public static float BodyTrigger(float speed, bool crouching, bool sprinting, bool night)
        {
            if (night)
            {
                return NightTrigger;
            }

            if (speed < MovingSpeed)
            {
                return 0f;
            }

            if (crouching)
            {
                return CrouchTrigger;
            }

            return sprinting ? SprintTrigger : WalkTrigger;
        }

        /// <summary>True when a body at <paramref name="body"/> scares a flock sitting at <paramref name="seats"/>.</summary>
        public static bool Scares(Vector3 body, Vector3 seats, float trigger)
        {
            if (trigger <= 0f || body.y > seats.y - BelowMargin)
            {
                return false;
            }

            float dx = body.x - seats.x;
            float dz = body.z - seats.z;
            return dx * dx + dz * dz <= trigger * trigger;
        }

        /// <summary>How far from a noise of the given radius flocks rise. At night only a noise right under them counts.</summary>
        public static float NoiseReach(float radius, bool night)
        {
            if (radius <= 0f)
            {
                return 0f;
            }

            float reach = radius >= ShotRadius ? ShotReach : radius * NoiseShare;
            return night ? Mathf.Min(reach, NightTrigger) : reach;
        }

        /// <summary>True when a noise at <paramref name="noise"/> of radius <paramref name="radius"/> puts up a flock at <paramref name="seats"/>.</summary>
        public static bool Hears(Vector3 noise, float radius, Vector3 seats, bool night)
        {
            float reach = NoiseReach(radius, night);
            return reach > 0f && (noise - seats).sqrMagnitude <= reach * reach;
        }

        /// <summary>True when a flock rising at <paramref name="seats"/> rises above the player at <paramref name="player"/>.</summary>
        public static bool RisesAbovePlayer(Vector3 seats, Vector3 player)
        {
            float dx = player.x - seats.x;
            float dz = player.z - seats.z;
            return dx * dx + dz * dz <= AbovePlayer * AbovePlayer;
        }

        /// <summary>Share of flocks away from the walls in rain of the given strength (0..1).</summary>
        public static float RainAbsence(float rain)
        {
            return Mathf.Clamp01((rain - 0.55f) / 0.45f) * MaxRainAbsence;
        }

        /// <summary>True when the flock with this seed keeps away in such rain. Heavier rain keeps away a superset.</summary>
        public static bool AwayInRain(uint seed, float rain)
        {
            return Unit(seed ^ 0x9E3779B9u) < RainAbsence(rain);
        }

        /// <summary>How long the flock with this seed circles before settling, seconds.</summary>
        public static float CircleSeconds(uint seed)
        {
            return Mathf.Lerp(MinCircling, MaxCircling, Unit(seed * 2654435761u));
        }

        /// <summary>
        /// The perch a flock that rose at <paramref name="from"/>, scared by something at
        /// <paramref name="cause"/>, settles on: among the free candidates between
        /// <see cref="MinRelocation"/> and <see cref="MaxRelocation"/> from where it rose and at
        /// least <see cref="AwayFromCause"/> from the cause, a pick weighted toward the middle of
        /// that range; -1 when there is none.
        /// </summary>
        public static int ChooseLanding(Vector3 from, Vector3 cause, IReadOnlyList<Vector3> candidates, IReadOnlyList<bool> free, uint roll)
        {
            int best = -1;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (!free[i])
                {
                    continue;
                }

                Vector3 c = candidates[i];
                float distance = Flat(c - from);
                if (distance < MinRelocation || distance > MaxRelocation || Flat(c - cause) < AwayFromCause)
                {
                    continue;
                }

                float middle = (MinRelocation + MaxRelocation) * 0.45f;
                float score = -Mathf.Abs(distance - middle) / MaxRelocation + Unit(roll + (uint)i * 0x85EBCA6Bu) * 0.6f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>
        /// The yaw (degrees) of a bird sitting on a perch whose floor side faces <paramref name="look"/>
        /// (degrees). A bird against the sky is turned side-on to whoever stands on that floor,
        /// because a profile reads as a bird and a head-on or tail-on one is a blob: nine in ten
        /// of high birds (a few more of low ones) sit across the line of sight, within 15 degrees.
        /// </summary>
        public static float SeatYaw(float look, float roll, float jitterA, float jitterB, bool high)
        {
            float sideOn = high ? 0.9f : 0.7f;
            if (roll < sideOn)
            {
                return look + (roll < sideOn * 0.5f ? 90f : -90f) + (jitterA - 0.5f) * 30f;
            }

            // The rest look out over the floor or back at the wall.
            return roll < sideOn + (1f - sideOn) * 0.6f ? look + (jitterA - 0.5f) * 100f : look + 180f + (jitterB - 0.5f) * 80f;
        }

        /// <summary>The angle (0..90 degrees) between a bird's body axis and the line from it to a viewer: 90 is exactly side-on.</summary>
        public static float ProfileAngle(float yaw, Vector3 toViewer)
        {
            float bearing = Mathf.Atan2(toViewer.x, toViewer.z) * Mathf.Rad2Deg;
            float diff = Mathf.Abs(Mathf.DeltaAngle(yaw, bearing));
            return diff > 90f ? 180f - diff : diff;
        }

        /// <summary>
        /// Birds on a high perch within <see cref="RavenPerches.HighSpacing"/> of another high flock
        /// would crowd the sky over the same corridor: true when a landing at <paramref name="candidate"/>
        /// (flat distance) is too close to one of <paramref name="highFlocks"/>.
        /// </summary>
        public static bool HighCrowded(Vector3 candidate, IReadOnlyList<Vector3> highFlocks)
        {
            for (int i = 0; i < highFlocks.Count; i++)
            {
                if (Flat(highFlocks[i] - candidate) < RavenPerches.HighSpacing)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A perched bird is drawn a little larger the farther it is from the camera, so far silhouettes keep a readable size (1 up to 8 m, 1.3 from 25 m).</summary>
        public static float DistanceBoost(float distance)
        {
            return 1f + 0.3f * Mathf.Clamp01((distance - 8f) / 17f);
        }

        public static float Flat(Vector3 v)
        {
            return Mathf.Sqrt(v.x * v.x + v.z * v.z);
        }

        /// <summary>A hash of <paramref name="x"/> in 0..1.</summary>
        public static float Unit(uint x)
        {
            x ^= x >> 16;
            x *= 0x7FEB352Du;
            x ^= x >> 15;
            x *= 0x846CA68Bu;
            x ^= x >> 16;
            return (x & 0xFFFFFF) / 16777216f;
        }
    }
}
