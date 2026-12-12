using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>One burning flare: where it lies, how far its light reaches and how long it has left.</summary>
    public struct BurningFlare
    {
        public Vector3 Position;
        public float LightRadius;
        public float SecondsLeft;
    }

    /// <summary>
    /// The flares burning in the world right now (DESIGN 4.3). Their light keeps the Lost away
    /// and draws the hunters from far off; enemies, the dread and the sound may read it. Kept by
    /// <c>Items</c>, moved with the origin, no allocation when read.
    /// </summary>
    public static class WorldFlares
    {
        private static readonly List<BurningFlare> s_burning = new List<BurningFlare>(4);
        private static bool s_shiftHooked;

        /// <summary>Burning flares, the newest last.</summary>
        public static IReadOnlyList<BurningFlare> Burning => s_burning;

        /// <summary>
        /// How much flare light reaches <paramref name="position"/>, 0..1: 1 at a flare, falling to 0
        /// at the edge of its light. The brightest flare counts.
        /// </summary>
        public static float LightAt(Vector3 position)
        {
            float best = 0f;
            for (int i = 0; i < s_burning.Count; i++)
            {
                BurningFlare flare = s_burning[i];
                float distance = Vector3.Distance(position, flare.Position);
                float light = 1f - distance / Mathf.Max(0.01f, flare.LightRadius);
                best = Mathf.Max(best, light);
            }

            return Mathf.Clamp01(best);
        }

        /// <summary>Replaces the list; called by the flares every frame.</summary>
        public static void Publish(List<BurningFlare> burning)
        {
            if (!s_shiftHooked)
            {
                s_shiftHooked = true;
                WorldEvents.OriginShifted += Shift;
            }

            s_burning.Clear();
            s_burning.AddRange(burning);
        }

        // Readers in the frame of a shift, before the flares publish again, see them where they are.
        private static void Shift(Vector3 offset)
        {
            for (int i = 0; i < s_burning.Count; i++)
            {
                BurningFlare flare = s_burning[i];
                flare.Position += offset;
                s_burning[i] = flare;
            }
        }

        /// <summary>Forgets every flare, between Play sessions and in tests.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            s_burning.Clear();
            if (s_shiftHooked)
            {
                s_shiftHooked = false;
                WorldEvents.OriginShifted -= Shift;
            }
        }
    }
}
