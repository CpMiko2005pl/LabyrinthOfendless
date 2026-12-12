namespace LabyrinthOfEndless.Sanity
{
    /// <summary>What the player's mind is exposed to at one moment; the director gathers it, <see cref="SanityRules"/> weighs it.</summary>
    public readonly struct SanityInputs
    {
        public SanityInputs(float darkness, float light, float dread, float corpse, float fire, bool inHideout, bool barred)
        {
            Darkness = darkness;
            Light = light;
            Dread = dread;
            Corpse = corpse;
            Fire = fire;
            InHideout = inHideout;
            Barred = barred;
        }

        /// <summary><c>Atmosphere.Darkness</c>: 0 by day, about 0.3 at dawn and dusk, 1 in deep night.</summary>
        public float Darkness { get; }

        /// <summary>How well the player is lit, 0..1: the flashlight, a flare or a fire nearby.</summary>
        public float Light { get; }

        /// <summary><c>Dread.Value</c>: how strongly Ono is felt, 0..1.</summary>
        public float Dread { get; }

        /// <summary>Nearness of the nearest body in sight, 0..1 (1 at the feet, 0 at the edge of the range).</summary>
        public float Corpse { get; }

        /// <summary>Warmth of the nearest burning fire, 0..1 (1 beside it).</summary>
        public float Fire { get; }

        /// <summary>True inside a hideout room.</summary>
        public bool InHideout { get; }

        /// <summary>True inside a hideout room behind a barred door.</summary>
        public bool Barred { get; }
    }
}
