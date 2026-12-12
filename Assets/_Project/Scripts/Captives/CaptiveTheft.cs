using LabyrinthOfEndless.Items;

namespace LabyrinthOfEndless.Captives
{
    /// <summary>
    /// What a thieving prisoner takes from the player's pockets: one thing, the kind picked from
    /// those the player has, a bandage or a flare twice as likely as a stone or a stick of chalk.
    /// Nothing tells the player; only the pockets show it.
    /// </summary>
    public static class CaptiveTheft
    {
        private static readonly SupplyKind[] Kinds = { SupplyKind.Bandage, SupplyKind.Flare, SupplyKind.Stone, SupplyKind.Chalk };
        private static readonly int[] Weights = { 2, 2, 1, 1 };

        /// <summary>The kind taken, or null when the pockets hold none of them. <paramref name="roll"/> is 0 to 1.</summary>
        public static SupplyKind? Choose(int bandages, int flares, int stones, int chalk, float roll)
        {
            int[] counts = { bandages, flares, stones, chalk };
            int total = 0;
            for (int i = 0; i < Kinds.Length; i++)
            {
                total += counts[i] > 0 ? Weights[i] : 0;
            }

            if (total == 0)
            {
                return null;
            }

            float pick = UnityEngine.Mathf.Clamp01(roll) * total;
            for (int i = 0; i < Kinds.Length; i++)
            {
                if (counts[i] <= 0)
                {
                    continue;
                }

                pick -= Weights[i];
                if (pick < 0f)
                {
                    return Kinds[i];
                }
            }

            for (int i = Kinds.Length - 1; i >= 0; i--)
            {
                if (counts[i] > 0)
                {
                    return Kinds[i];
                }
            }

            return null;
        }

        /// <summary>Takes it out of <paramref name="bag"/>: one bandage, flare or stone, or a whole stick of chalk.</summary>
        public static SupplyKind? Steal(Supplies bag, float roll)
        {
            if (bag == null)
            {
                return null;
            }

            SupplyKind? kind = Choose(bag.Bandages, bag.Flares, bag.Stones, bag.Chalk, roll);
            switch (kind)
            {
                case SupplyKind.Bandage:
                    bag.Restore(bag.Bandages - 1, bag.Lamp.Remaining, bag.Lamp.IsOn);
                    break;
                case SupplyKind.Flare:
                    bag.UseFlare();
                    break;
                case SupplyKind.Stone:
                    bag.UseStone();
                    break;
                case SupplyKind.Chalk:
                    for (int i = 0; i < Supplies.ChalkPerStick && bag.UseChalk(); i++)
                    {
                    }

                    break;
            }

            return kind;
        }
    }
}
