namespace LabyrinthOfEndless.Items
{
    /// <summary>
    /// What lies at a loot spot or on a crate, from the spot's own hash: the same spot always
    /// holds the same thing. Rounds are the commonest find, flares the rarest
    /// (ranking changed 2026-12-13; see the weights note below).
    /// </summary>
    public static class LootTable
    {
        /// <summary>Number of kinds of pickup.</summary>
        public const int KindCount = (int)SupplyKind.Chalk + 1;

        // Weights in the order of SupplyKind; they add up to 100.
        // Tuned 2026-12-13 (docs/balans-2026-12-13.md): rounds and batteries up,
        // stones and chalk down -- the average player ran dry of rounds by ~2 km
        // while stones and chalk piled at their caps.
        private static readonly int[] s_weights = { 25, 17, 19, 18, 9, 12 };

        /// <summary>The kind for a spot whose hash is <paramref name="hash"/>.</summary>
        public static SupplyKind Pick(uint hash)
        {
            int roll = (int)((hash >> 8) % 100u);
            for (int i = 0; i < s_weights.Length; i++)
            {
                roll -= s_weights[i];
                if (roll < 0)
                {
                    return (SupplyKind)i;
                }
            }

            return SupplyKind.Stone;
        }

        /// <summary>The weight of <paramref name="kind"/> in 100 finds, for tests and tuning.</summary>
        public static int WeightOf(SupplyKind kind) => s_weights[(int)kind];
    }
}
