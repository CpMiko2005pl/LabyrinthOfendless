namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// One leaf, blade or frond in a foliage atlas: its cell in UV space and the point on the
    /// cell's bottom edge where it is attached to the plant.
    /// </summary>
    public readonly struct FoliageSprite
    {
        /// <summary>Builds a sprite from a pixel box of the source image (y grows downward).</summary>
        /// <param name="atlasSize">Side of the square source image, in pixels.</param>
        /// <param name="pivotX">Pixel column of the attachment point on the bottom edge.</param>
        public FoliageSprite(int atlasSize, int left, int top, int right, int bottom, int pivotX)
        {
            float scale = 1f / atlasSize;
            UMin = left * scale;
            UMax = right * scale;
            VMin = 1f - bottom * scale;
            VMax = 1f - top * scale;
            Pivot = (pivotX - left) / (float)(right - left);
            Aspect = (right - left) / (float)(bottom - top);
        }

        public float UMin { get; }

        public float UMax { get; }

        /// <summary>The attached end.</summary>
        public float VMin { get; }

        /// <summary>The tip.</summary>
        public float VMax { get; }

        /// <summary>Where along the bottom edge the sprite is attached, 0 (left) .. 1 (right).</summary>
        public float Pivot { get; }

        /// <summary>Width divided by height.</summary>
        public float Aspect { get; }
    }
}
