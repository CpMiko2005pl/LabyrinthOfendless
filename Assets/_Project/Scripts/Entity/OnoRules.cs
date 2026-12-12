using UnityEngine;

namespace LabyrinthOfEndless.Entity
{
    /// <summary>
    /// The pure rules of an episode: how fast it closes in, how much dread it spreads, what
    /// hides the player and when it is over. No scene access, so they are tested directly.
    /// </summary>
    public static class OnoRules
    {
        /// <summary>True when it may move this frame: unobserved, for a moment at least.</summary>
        public static bool MayMove(bool watched, float unwatchedSeconds, OnoTuning tuning)
        {
            return !watched && unwatchedSeconds >= tuning.UnwatchedGrace;
        }

        /// <summary>
        /// Speed while unobserved, m/s, by the distance left to the player: slower near, a
        /// sprint in between, much faster far away (a turned back costs many metres).
        /// </summary>
        public static float Speed(float distance, bool firstEpisode, int depth, OnoTuning tuning)
        {
            float speed;
            if (distance <= tuning.NearDistance)
            {
                speed = tuning.NearSpeed;
            }
            else if (distance >= tuning.FarDistance)
            {
                speed = tuning.FarSpeed;
            }
            else
            {
                float t = (distance - tuning.NearDistance) / (tuning.FarDistance - tuning.NearDistance);
                speed = t < 0.5f
                    ? Mathf.Lerp(tuning.NearSpeed, tuning.MidSpeed, t * 2f)
                    : Mathf.Lerp(tuning.MidSpeed, tuning.FarSpeed, t * 2f - 1f);
            }

            speed *= 1f + tuning.SpeedPerDepth * Mathf.Clamp(depth, 0, 5);
            return firstEpisode ? speed * tuning.FirstEpisodeSpeedScale : speed;
        }

        /// <summary>
        /// The dread an episode aims for. During the announcement it climbs to
        /// <see cref="OnoTuning.AnnounceDread"/>; while the figure stalks, it grows with its
        /// nearness to full at <see cref="OnoTuning.FullDreadDistance"/>; at a barred door it stays
        /// high; withdrawing in view it lingers; with no episode it is zero.
        /// </summary>
        public static float TargetDread(OnoPhase phase, float announceProgress, float distance, bool atDoor, bool figureShown, OnoTuning tuning)
        {
            switch (phase)
            {
                case OnoPhase.Announcing:
                    return tuning.AnnounceDread * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(announceProgress));
                case OnoPhase.Stalking:
                    float near = Mathf.InverseLerp(tuning.FarDreadDistance, tuning.FullDreadDistance, distance);
                    float dread = Mathf.Lerp(tuning.AnnounceDread, 1f, near);
                    return atDoor ? Mathf.Max(dread, tuning.HideoutDread) : dread;
                case OnoPhase.Withdrawing:
                    return figureShown ? tuning.LingerDread : 0f;
                default:
                    return 0f;
            }
        }

        /// <summary>
        /// What hides the player. A barred hideout always does (it cannot pass the door); water
        /// at least <see cref="OnoTuning.WaterDepth"/> deep, or tall grass while crouched and
        /// still, only while it is not already close.
        /// </summary>
        public static OnoCover Cover(float waterDepth, bool tallGrass, bool crouched, float planarSpeed, bool inBarredHideout, float distance, OnoTuning tuning)
        {
            if (inBarredHideout)
            {
                return OnoCover.Hideout;
            }

            if (distance < tuning.HideMinDistance)
            {
                return OnoCover.None;
            }

            if (waterDepth >= tuning.WaterDepth)
            {
                return OnoCover.Water;
            }

            return tallGrass && crouched && planarSpeed <= tuning.StillSpeed ? OnoCover.Grass : OnoCover.None;
        }

        /// <summary>How long the player must stay in a cover before it gives up, seconds.</summary>
        public static float LoseSeconds(OnoCover cover, OnoTuning tuning)
        {
            switch (cover)
            {
                case OnoCover.Water: return tuning.WaterLoseSeconds;
                case OnoCover.Grass: return tuning.GrassLoseSeconds;
                case OnoCover.Hideout: return tuning.HideoutWaitSeconds;
                default: return float.PositiveInfinity;
            }
        }

        /// <summary>
        /// True when an episode is over by the clock: a night episode at dawn, a day episode
        /// after <see cref="OnoTuning.DayEpisodeSeconds"/>, any after
        /// <see cref="OnoTuning.MaxEpisodeSeconds"/>.
        /// </summary>
        public static bool TimeIsUp(bool nightEpisode, float darkness, float episodeSeconds, OnoTuning tuning)
        {
            if (episodeSeconds >= tuning.MaxEpisodeSeconds)
            {
                return true;
            }

            return nightEpisode ? darkness < tuning.DawnDarkness : episodeSeconds >= tuning.DayEpisodeSeconds;
        }
    }
}
