namespace LabyrinthOfEndless.Combat
{
    /// <summary>
    /// The wounded and the trail they leave (DESIGN.md 4.3): the wound says when a drop falls,
    /// the water decides whether it stays. Wading deeper than <see cref="DeepWater"/> breaks the
    /// trail, and a drop that falls into any water is lost. Dressing the wound also breaks it.
    /// Plain C#.
    /// </summary>
    public sealed class BloodBleeding
    {
        /// <summary>Water deeper than this, metres, washes the trail off.</summary>
        public const float DeepWater = 0.15f;

        private readonly BloodTrail _trail;

        public BloodBleeding(BloodTrail trail)
        {
            _trail = trail;
        }

        public BloodWound Wound { get; } = new BloodWound();

        public BloodTrail Trail => _trail;

        /// <summary>
        /// Advances one frame: <paramref name="moved"/> metres walked, standing in
        /// <paramref name="waterDepth"/> metres of water. True when a drop should be laid at the feet.
        /// </summary>
        public bool Tick(float deltaTime, float moved, float waterDepth)
        {
            if (waterDepth > DeepWater)
            {
                _trail.Break();
            }

            bool falls = Wound.Tick(deltaTime, moved);
            return falls && waterDepth <= 0f;
        }

        /// <summary>The wound is dressed: no more drops, and the trail ends here.</summary>
        public void Dress()
        {
            if (Wound.IsBleeding)
            {
                _trail.Break();
            }

            Wound.Dress();
        }
    }
}
