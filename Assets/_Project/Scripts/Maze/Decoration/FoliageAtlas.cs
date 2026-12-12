namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Where the leaves, blades and fronds lie in the three packed foliage atlases. The boxes
    /// were measured on the opacity maps of the 2K sources (Textures/Foliage); the packed
    /// textures keep the layout, so the same UVs hold at any resolution.
    /// </summary>
    public static class FoliageAtlas
    {
        private const int SourceSize = 2048;

        /// <summary>
        /// Columns of the ivy atlas that FoliageMaterialBuilder paints as a straight strip of
        /// bark, in the empty margin right of the leaves and outside <see cref="IvySpray"/>.
        /// Vine stems are cut from the middle of the strip.
        /// </summary>
        public const int StemStripLeft = 1910;
        public const int StemStripRight = 2010;

        /// <summary>
        /// Column of the ivy atlas the thin winding vine of a spray follows, between the two
        /// columns of leaves; FoliageMaterialBuilder paints it with a petiole to every leaf.
        /// </summary>
        public const int SprayVineColumn = 1045;

        /// <summary>LeafSet017: six ivy leaves, tips up, attached by the petiole at the bottom.</summary>
        public static readonly FoliageSprite[] IvyLeaves =
        {
            new FoliageSprite(SourceSize, 91, 21, 791, 679, 463),
            new FoliageSprite(SourceSize, 1259, 97, 1800, 658, 1418),
            new FoliageSprite(SourceSize, 118, 744, 842, 1399, 328),
            new FoliageSprite(SourceSize, 1271, 797, 1875, 1315, 1468),
            new FoliageSprite(SourceSize, 80, 1408, 894, 2033, 313),
            new FoliageSprite(SourceSize, 1199, 1403, 1853, 2011, 1396),
        };

        /// <summary>
        /// The whole ivy atlas as one card: a spray of six leaves on both sides of a thin winding
        /// vine, each leaf on its petiole. Sprays give the ivy its mass; single leaves stand on
        /// top of them.
        /// </summary>
        public static readonly FoliageSprite IvySpray = new FoliageSprite(SourceSize, 80, 21, 1875, 2033, SprayVineColumn);

        /// <summary>A piece of bark for the vine stems; v runs along the stem.</summary>
        public static readonly FoliageSprite IvyStem = new FoliageSprite(SourceSize, 1935, 64, 1985, 1984, 1960);

        /// <summary>Foliage001: nine grass blades, feet on the bottom edge.</summary>
        public static readonly FoliageSprite[] GrassBlades =
        {
            new FoliageSprite(SourceSize, 68, 181, 194, 1866, 116),
            new FoliageSprite(SourceSize, 300, 110, 381, 1866, 340),
            new FoliageSprite(SourceSize, 419, 154, 604, 1864, 543),
            new FoliageSprite(SourceSize, 688, 186, 777, 1857, 728),
            new FoliageSprite(SourceSize, 840, 194, 1010, 1864, 975),
            new FoliageSprite(SourceSize, 1099, 223, 1184, 1874, 1150),
            new FoliageSprite(SourceSize, 1286, 282, 1439, 1871, 1304),
            new FoliageSprite(SourceSize, 1487, 216, 1606, 1868, 1516),
            new FoliageSprite(SourceSize, 1663, 244, 1963, 1866, 1712),
        };

        /// <summary>
        /// Foliage006: seven long straight blades, tips up, cut foot at the bottom (the two
        /// branching stems right of them are left out). Drawn tall and dark they are reeds.
        /// </summary>
        public static readonly FoliageSprite[] ReedBlades =
        {
            new FoliageSprite(SourceSize, 160, 110, 226, 1962, 175),
            new FoliageSprite(SourceSize, 431, 14, 494, 884, 473),
            new FoliageSprite(SourceSize, 455, 995, 529, 2032, 504),
            new FoliageSprite(SourceSize, 782, 42, 842, 916, 812),
            new FoliageSprite(SourceSize, 787, 1036, 848, 1995, 816),
            new FoliageSprite(SourceSize, 1030, 1063, 1139, 2008, 1109),
            new FoliageSprite(SourceSize, 1085, 31, 1130, 942, 1123),
        };

        /// <summary>fern_02: five fronds, tips up, stalk at the bottom.</summary>
        public static readonly FoliageSprite[] FernFronds =
        {
            new FoliageSprite(SourceSize, 173, 221, 489, 1951, 338),
            new FoliageSprite(SourceSize, 634, 43, 940, 1571, 775),
            new FoliageSprite(SourceSize, 1032, 47, 1357, 1032, 1235),
            new FoliageSprite(SourceSize, 1041, 1038, 1295, 1985, 1183),
            new FoliageSprite(SourceSize, 1454, 215, 1722, 1842, 1620),
        };
    }
}
