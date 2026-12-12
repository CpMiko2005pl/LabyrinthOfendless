using UnityEngine;

namespace LabyrinthOfEndless.Entity
{
    /// <summary>
    /// When an Ono episode begins. Never in the first minutes of a run, never in the start
    /// region before the first night, never sooner than <see cref="OnoTuning.MinPause"/> after
    /// the last one. Mostly at night, more often the deeper the player is; by day only deep
    /// down and in thick fog. A seeded dice roll every <see cref="OnoTuning.CheckInterval"/>.
    /// </summary>
    public sealed class OnoSchedule
    {
        private readonly OnoTuning _tuning;
        private readonly System.Random _random;
        private float _untilCheck;
        private float _sinceLastEpisode = float.PositiveInfinity;

        public OnoSchedule(OnoTuning tuning, int seed)
        {
            _tuning = tuning;
            _random = new System.Random(seed ^ 0x0A0A0A);
            _untilCheck = tuning.CheckInterval;
        }

        /// <summary>True once it has been night in this run.</summary>
        public bool NightSeen { get; private set; }

        /// <summary>Episodes begun in this run.</summary>
        public int Episodes { get; private set; }

        /// <summary>True until the first episode of the run has begun: that one is gentler.</summary>
        public bool NextIsFirst => Episodes == 0;

        /// <summary>True when it is night for Ono.</summary>
        public bool IsNight(float darkness) => darkness >= _tuning.NightDarkness;

        /// <summary>True when the rules let an episode begin now; the dice still decide.</summary>
        public bool Allowed(in OnoConditions conditions)
        {
            if (conditions.RunSeconds < _tuning.MinRunSeconds || _sinceLastEpisode < _tuning.MinPause)
            {
                return false;
            }

            bool night = IsNight(conditions.Darkness);
            if (conditions.InStartRegion && !NightSeen && !night)
            {
                return false;
            }

            return night || (NightSeen && conditions.Depth >= _tuning.DayMinDepth && conditions.VisibilityRange <= _tuning.DayFogVisibility);
        }

        /// <summary>Chance of a roll succeeding now, 0..1; zero when not <see cref="Allowed"/>.</summary>
        public float Chance(in OnoConditions conditions)
        {
            if (!Allowed(conditions))
            {
                return 0f;
            }

            int depth = Mathf.Max(0, conditions.Depth);
            if (IsNight(conditions.Darkness))
            {
                float chance = Mathf.Min(_tuning.MaxNightChance, _tuning.NightChance + _tuning.NightChancePerDepth * depth);
                return NextIsFirst ? Mathf.Max(chance, _tuning.FirstNightChance) : chance;
            }

            return Mathf.Min(_tuning.MaxDayChance, _tuning.DayChancePerDepth * depth);
        }

        /// <summary>Advances the clock; true when an episode should begin now.</summary>
        public bool Tick(float deltaTime, in OnoConditions conditions)
        {
            if (IsNight(conditions.Darkness))
            {
                NightSeen = true;
            }

            _sinceLastEpisode += deltaTime;
            _untilCheck -= deltaTime;
            if (_untilCheck > 0f)
            {
                return false;
            }

            _untilCheck = _tuning.CheckInterval;
            float chance = Chance(conditions);
            return chance > 0f && _random.NextDouble() < chance;
        }

        /// <summary>A random number 0..1 from the schedule's own dice (announcement length and the like).</summary>
        public float NextRandom() => (float)_random.NextDouble();

        /// <summary>An episode has begun (by the dice or forced).</summary>
        public void Began()
        {
            Episodes++;
            _sinceLastEpisode = 0f;
        }

        /// <summary>An episode is over: the pause starts now.</summary>
        public void Ended()
        {
            _sinceLastEpisode = 0f;
            _untilCheck = _tuning.CheckInterval;
        }
    }
}
