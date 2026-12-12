using System;
using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// The ravens of the labyrinth (Scripts/Wildlife), for every system that only has to talk to
    /// them: the world's omens, the dead, the sound. Anyone may call in here; the flocks
    /// themselves live in <c>LabyrinthOfEndless.Wildlife.RavenField</c>, which listens.
    /// </summary>
    public static class Ravens
    {
        private static Action s_allTakeOff;
        private static Action<Vector3, bool> s_tookOff;
        private static readonly Dictionary<long, Vector3> s_gatherings = new Dictionary<long, Vector3>();
        private static bool s_shiftHooked;

        /// <summary>
        /// Every raven in the loaded world takes off at once, with a great clatter, circles and
        /// settles somewhere else: the omen before the labyrinth rebuilds itself.
        /// </summary>
        public static void AllTakeOff()
        {
            s_allTakeOff?.Invoke();
        }

        /// <summary>
        /// Ravens gather and circle, silent and high, over <paramref name="scenePosition"/> (a body
        /// on the ground) until <see cref="Disperse"/> is called with the same key. Calling again
        /// with the same key moves the place. The position follows origin shifts by itself.
        /// </summary>
        public static void GatherOver(long key, Vector3 scenePosition)
        {
            HookShift();
            s_gatherings[key] = scenePosition;
        }

        /// <summary>The ravens over the place given to <see cref="GatherOver"/> under this key fly off.</summary>
        public static void Disperse(long key)
        {
            s_gatherings.Remove(key);
        }

        /// <summary>The places ravens gather over now (key, scene position). Read only.</summary>
        public static IReadOnlyDictionary<long, Vector3> Gatherings => s_gatherings;

        /// <summary>For the ravens: they are told to rise at once (<see cref="AllTakeOff"/>).</summary>
        public static event Action AllTakeOffRequested
        {
            add => s_allTakeOff += value;
            remove => s_allTakeOff -= value;
        }

        /// <summary>
        /// A flock has just taken off (scene position of its perch; true when it rose above the
        /// player and so gives them away). The sound and the director may listen.
        /// </summary>
        public static event Action<Vector3, bool> FlockTookOff
        {
            add => s_tookOff += value;
            remove => s_tookOff -= value;
        }

        /// <summary>For the ravens: a flock has taken off.</summary>
        public static void RaiseFlockTookOff(Vector3 scenePosition, bool abovePlayer)
        {
            s_tookOff?.Invoke(scenePosition, abovePlayer);
        }

        /// <summary>Birds near the player now: perched and in the air (for the debug readout and tests).</summary>
        public static int Perched { get; private set; }

        public static int Flying { get; private set; }

        /// <summary>For the ravens: how many birds there are now.</summary>
        public static void PublishCounts(int perched, int flying)
        {
            Perched = perched;
            Flying = flying;
        }

        private static void HookShift()
        {
            if (s_shiftHooked)
            {
                return;
            }

            s_shiftHooked = true;
            WorldEvents.OriginShifted += Shift;
        }

        private static readonly List<long> s_keys = new List<long>();

        private static void Shift(Vector3 offset)
        {
            s_keys.Clear();
            s_keys.AddRange(s_gatherings.Keys);
            for (int i = 0; i < s_keys.Count; i++)
            {
                s_gatherings[s_keys[i]] += offset;
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_allTakeOff = null;
            s_tookOff = null;
            s_gatherings.Clear();
            s_shiftHooked = false;
            Perched = 0;
            Flying = 0;
        }
    }
}
