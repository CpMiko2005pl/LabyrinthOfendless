using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// Which land a region belongs to, and the names the player sees. The land is a pure
    /// function of the world seed and the region's coordinates, so the generator, the sky and
    /// the sound agree without talking to each other, and a land can be asked for a region
    /// that is not loaded.
    /// <para>
    /// Row 0 (where the player wakes) and everything behind it is Overgrown Walls. Row 1, from
    /// about 0.4 km toward the Beacon, is mostly Misty Marshes with some columns still
    /// overgrown; rows 2 and 3 are mostly Dead Forest with pockets of marsh; rows 4 to 6 belong mostly
    /// to the hunters. Rows 7 to 9 (from about 2.7 km) are mostly Popielisko, every fourth region
    /// staying with the hunters; row 10 mixes the three deep lands evenly. Rows 11 to 15
    /// (from about 4 km) are mostly Blade Mury, the rest staying with those three deep lands.
    /// From row 16 (about 6 km) Głębia takes most regions, the rest staying with the four
    /// deep lands above it; Głębia never occurs shallower than that.
    /// </para>
    /// </summary>
    public static class LandMap
    {
        /// <summary>Number of lands in <see cref="LandKind"/>.</summary>
        public const int Count = 7;

        /// <summary>Share of the columns of row 1 that stay Overgrown Walls.</summary>
        public const float RowOneOvergrownShare = 0.25f;

        /// <summary>Share of the regions of rows 2 and 3 that are marsh pockets in the forest.</summary>
        public const float ForestMarshShare = 0.3f;

        private const uint LandSalt = 0x4C414E44u;

        /// <summary>
        /// For testing in the Editor only: the land of the region the player wakes in, instead
        /// of Overgrown Walls. Null (the default) leaves the world as it is. The Editor menu
        /// Tools/Labyrinth/Lands sets it; a build never does.
        /// </summary>
        public static LandKind? HomeOverride { get; set; }

        /// <summary>The land of a region of a world. (0, 0) is where the player wakes, +Y is toward the Beacon.</summary>
        public static LandKind Of(int worldSeed, Vector2Int region)
        {
            if (region.x == 0 && region.y == 0)
            {
                return HomeOverride ?? LandKind.OvergrownWalls;
            }

            if (region.y <= 0)
            {
                return LandKind.OvergrownWalls;
            }

            float roll = Roll(worldSeed, region.x, region.y);
            if (region.y == 1)
            {
                return roll < RowOneOvergrownShare ? LandKind.OvergrownWalls : LandKind.MistyMarshes;
            }

            if (region.y <= 3)
            {
                return roll < ForestMarshShare ? LandKind.MistyMarshes : LandKind.DeadForest;
            }

            // A row spans 64 * 6 m. The fourth begins at about 1.54 km.
            if (region.y <= 6)
            {
                return roll < 0.22f ? LandKind.DeadForest : LandKind.HunterQuarter;
            }

            // Popielisko (docs/krainy/popielisko.md §1): mostly ash from row 7, every fourth
            // region staying with the previous land; row 10 mixes the three deep lands evenly.
            // Rows up to 10 must stay exactly as muse10 left them (regression hashes).
            if (region.y <= 9)
            {
                return roll < 0.25f ? LandKind.HunterQuarter : LandKind.Popielisko;
            }

            if (region.y == 10)
            {
                return roll < 1f / 3f ? LandKind.Popielisko : roll < 2f / 3f ? LandKind.HunterQuarter : LandKind.DeadForest;
            }

            // Blade Mury (docs/krainy/blade_mury.md §4): rows 11 to 15 (from about 4 km)
            // are 55% pale walls; the rest is split evenly over the three deep lands of
            // the row-10 mix (15% each). Rows up to 15 must stay exactly as muse11 left
            // them (regression hashes).
            if (region.y <= 15)
            {
                if (roll < 0.55f)
                {
                    return LandKind.BladeMury;
                }

                return roll < 0.70f ? LandKind.Popielisko : roll < 0.85f ? LandKind.HunterQuarter : LandKind.DeadForest;
            }

            // Głębia (docs/krainy/glebia.md §2): from row 16 (a row spans 384 m, so the
            // sixteenth begins at about 6.1 km) the black stone takes 55% of the regions;
            // the rest is split evenly over the four deep lands above it (11.25% each).
            if (roll < 0.55f)
            {
                return LandKind.Glebia;
            }

            return roll < 0.6625f ? LandKind.BladeMury
                : roll < 0.775f ? LandKind.Popielisko
                : roll < 0.8875f ? LandKind.HunterQuarter
                : LandKind.DeadForest;
        }

        /// <summary>The name of a land as the player reads it.</summary>
        public static string DisplayName(LandKind land)
        {
            switch (land)
            {
                case LandKind.MistyMarshes: return "Mgliste Mokradła";
                case LandKind.HunterQuarter: return "Dzielnica Łowców";
                case LandKind.DeadForest: return "Martwy Las";
                case LandKind.Popielisko: return "Popielisko";
                case LandKind.BladeMury: return "Blade Mury";
                case LandKind.Glebia: return "Głębia";
                default: return "Zarośnięte Mury";
            }
        }

        // A value in [0, 1) from the seed and the coordinates, the same on every machine.
        private static float Roll(int worldSeed, int x, int y)
        {
            unchecked
            {
                uint hash = (uint)worldSeed * 0x9E3779B1u ^ LandSalt;
                hash = Mix(hash ^ (uint)x * 0x85EBCA77u);
                hash = Mix(hash ^ (uint)y * 0xC2B2AE3Du);
                return (hash >> 8) * (1f / 16777216f);
            }
        }

        private static uint Mix(uint hash)
        {
            unchecked
            {
                hash ^= hash >> 16;
                hash *= 0x7FEB352Du;
                hash ^= hash >> 15;
                hash *= 0x846CA68Bu;
                hash ^= hash >> 16;
                return hash;
            }
        }
    }
}
