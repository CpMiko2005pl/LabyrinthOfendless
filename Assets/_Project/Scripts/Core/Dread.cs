using System;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// How strongly Ono ("It", Scripts/Entity) is felt right now, for everything that only has
    /// to react to it: the ambience falls silent, fires dim and gutter, Ono's own sound layer
    /// swells. <see cref="Value"/> runs from 0 (nothing) to 1 (it is at arm's length): it rises
    /// during the announcement of an episode and with Ono's nearness, and falls slowly after it
    /// has gone. An episode is the whole visit, from the first sign to its withdrawal;
    /// <see cref="EpisodeBegan"/> and <see cref="EpisodeEnded"/> mark it. Ono's director
    /// publishes here every frame; nothing else writes. While no director runs, all is calm.
    /// </summary>
    public static class Dread
    {
        private static GameObject s_figure;
        private static Action s_began;
        private static Action s_ended;

        /// <summary>Dread now, 0..1. Read it every frame; it changes smoothly.</summary>
        public static float Value
        {
            get => Mathf.Max(s_entityDread, 0.2f * AnomalyPresence.Strength);
            private set => s_entityDread = value;
        }

        private static float s_entityDread;

        /// <summary>True from the first sign of an episode until Ono has withdrawn.</summary>
        public static bool EpisodeActive { get; private set; }

        /// <summary>Episodes begun since the scene started.</summary>
        public static int EpisodeCount { get; private set; }

        /// <summary>True while Ono's figure stands somewhere in the world.</summary>
        public static bool FigurePresent { get; private set; }

        /// <summary>Feet of Ono's figure in the scene, while <see cref="FigurePresent"/>; republished every frame, so it follows origin shifts.</summary>
        public static Vector3 FigurePosition { get; private set; }

        /// <summary>Raised when an episode begins: the announcement starts now.</summary>
        public static event Action EpisodeBegan
        {
            add => s_began += value;
            remove => s_began -= value;
        }

        /// <summary>Raised when an episode is over: Ono has gone; <see cref="Value"/> keeps falling slowly for a while.</summary>
        public static event Action EpisodeEnded
        {
            add => s_ended += value;
            remove => s_ended -= value;
        }

        /// <summary>
        /// True when <paramref name="source"/> is Ono's figure: the source of the hit that kills
        /// the player when it reaches them (<c>DamageInfo.Source</c>), so the death summary and
        /// the predecessor's note can name it. Stays true after the figure is gone.
        /// </summary>
        public static bool IsFigure(GameObject source)
        {
            return source is object && ReferenceEquals(source, s_figure);
        }

        /// <summary>
        /// Light kept by a fire at a given dread, 0..1: fires burn lower as Ono comes and are
        /// down to about a third when it is at arm's length.
        /// </summary>
        public static float FireLight(float dread)
        {
            return 1f - 0.68f * Mathf.Clamp01(dread);
        }

        /// <summary>Volume kept by birds and insects at a given dread: they fall silent as it comes.</summary>
        public static float WildlifeVolume(float dread)
        {
            return 1f - Mathf.Clamp01(dread);
        }

        /// <summary>
        /// Moves a dread value toward its target: up at <paramref name="risePerSecond"/>, down at
        /// <paramref name="fallPerSecond"/>, so it can climb fast and fade slowly.
        /// </summary>
        public static float Step(float current, float target, float deltaTime, float risePerSecond, float fallPerSecond)
        {
            target = Mathf.Clamp01(target);
            float rate = target > current ? risePerSecond : fallPerSecond;
            return Mathf.Clamp01(Mathf.MoveTowards(current, target, rate * Mathf.Max(0f, deltaTime)));
        }

        /// <summary>For Ono's director: the dread of this frame.</summary>
        public static void Publish(float value)
        {
            Value = Mathf.Clamp01(value);
        }

        /// <summary>For Ono's director: where its figure stands this frame, or that it stands nowhere.</summary>
        public static void PublishFigure(GameObject figure, Vector3 position)
        {
            FigurePresent = figure != null;
            FigurePosition = position;
            if (figure != null)
            {
                s_figure = figure;
            }
        }

        /// <summary>For Ono's director: an episode begins. Does nothing while one is running.</summary>
        public static void BeginEpisode()
        {
            if (EpisodeActive)
            {
                return;
            }

            EpisodeActive = true;
            EpisodeCount++;
            s_began?.Invoke();
        }

        /// <summary>For Ono's director: the episode is over. Does nothing while none is running.</summary>
        public static void EndEpisode()
        {
            if (!EpisodeActive)
            {
                return;
            }

            EpisodeActive = false;
            s_ended?.Invoke();
        }

        /// <summary>Back to calm: no dread, no episode, no figure, no listeners kept.</summary>
        public static void Reset()
        {
            Value = 0f;
            EpisodeActive = false;
            EpisodeCount = 0;
            FigurePresent = false;
            FigurePosition = Vector3.zero;
            s_figure = null;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Reset();
            s_began = null;
            s_ended = null;
        }
    }
}
