using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// How far the player can still trust their own eyes and ears (DESIGN 4.3, stage 6).
    /// <see cref="Value"/> runs from 1 (clear-headed) to 0 (nothing heard or seen can be
    /// trusted): it falls in darkness without light, near Ono (<see cref="Dread"/>) and near
    /// the dead, and comes back by a fire, by day and in a hideout. Below the thresholds the
    /// player hears steps and whispers that are not there, glimpses a figure at the edge of
    /// sight and sees the picture sway. Hallucinations never hurt: no damage, no noise for the
    /// enemies. The sanity director (Scripts/Sanity) publishes here every frame; nothing else
    /// writes. While none runs the player is clear-headed.
    /// </summary>
    public static class Sanity
    {
        /// <summary>Below this the picture starts to sway.</summary>
        public const float SwayBelow = 0.5f;

        /// <summary>Below this the player hears steps that are not there.</summary>
        public const float PhantomStepsBelow = 0.6f;

        /// <summary>Below this the player hears whispering breath behind them.</summary>
        public const float WhispersBelow = 0.4f;

        /// <summary>Below this a figure shows at the edge of sight and is gone when looked at.</summary>
        public const float FigureBelow = 0.3f;

        /// <summary>Sanity now, 0..1 (1 is clear-headed). Read it every frame; it changes smoothly.</summary>
        public static float Value { get; private set; } = 1f;

        /// <summary>
        /// How deep below <paramref name="threshold"/> a sanity <paramref name="value"/> lies, 0..1:
        /// 0 at the threshold and above, 1 at no sanity at all. Each hallucination grows with it.
        /// </summary>
        public static float Below(float value, float threshold)
        {
            if (threshold <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01((threshold - value) / threshold);
        }

        /// <summary>For the sanity director: the sanity of this frame.</summary>
        public static void Publish(float value)
        {
            Value = Mathf.Clamp01(value);
        }

        private static float? s_start;

        /// <summary>
        /// For the save: the run being continued starts at this sanity instead of a clear head.
        /// The director takes it (<see cref="TakeStart"/>) when its world is ready.
        /// </summary>
        public static void StartAt(float value)
        {
            s_start = Mathf.Clamp01(value);
        }

        /// <summary>For the sanity director: where a new world's sanity starts, 1 unless a continued run said otherwise. One use.</summary>
        public static float TakeStart()
        {
            float start = s_start ?? 1f;
            s_start = null;
            return start;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetStart()
        {
            s_start = null;
        }

        /// <summary>Back to a clear head, between Play sessions, runs and tests.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            Value = 1f;
        }
    }
}
