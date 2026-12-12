namespace LabyrinthOfEndless.Entity
{
    /// <summary>
    /// How long the player has stayed hidden from Ono, and whether it has lost them. Time in
    /// cover adds up; out of cover it drains twice as fast; a loud noise at the player clears
    /// it. Moving from one cover to another keeps the time already gathered.
    /// </summary>
    public sealed class OnoTrail
    {
        /// <summary>Seconds gathered in cover.</summary>
        public float Hidden { get; private set; }

        /// <summary>The cover of the last tick.</summary>
        public OnoCover Cover { get; private set; }

        /// <summary>True once the player stayed hidden long enough; stays true until <see cref="Clear"/>.</summary>
        public bool Lost { get; private set; }

        /// <summary>
        /// Advances by <paramref name="deltaTime"/> in <paramref name="cover"/>; true once the
        /// trail is lost. <paramref name="counting"/> false holds the time (a barred hideout
        /// counts only once it stands at the door).
        /// </summary>
        public bool Tick(OnoCover cover, float deltaTime, bool counting, OnoTuning tuning)
        {
            Cover = cover;
            if (Lost)
            {
                return true;
            }

            if (cover == OnoCover.None)
            {
                Hidden = System.Math.Max(0f, Hidden - deltaTime * 2f);
                return false;
            }

            if (counting)
            {
                Hidden += deltaTime;
            }

            Lost = Hidden >= OnoRules.LoseSeconds(cover, tuning);
            return Lost;
        }

        /// <summary>A noise gives the player away: the hidden time starts over.</summary>
        public void Disturb()
        {
            if (!Lost)
            {
                Hidden = 0f;
            }
        }

        /// <summary>A new episode: nothing gathered, nothing lost.</summary>
        public void Clear()
        {
            Hidden = 0f;
            Cover = OnoCover.None;
            Lost = false;
        }
    }
}
