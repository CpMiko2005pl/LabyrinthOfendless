using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// One ivy card of a vegetation plan, in region space: a single leaf, or a spray of
    /// leaves (<see cref="SpraySprite"/>).
    /// </summary>
    public readonly struct IvyLeaf
    {
        /// <summary>Value of <see cref="Sprite"/> for a spray: <see cref="FoliageAtlas.IvySpray"/>.</summary>
        public const int SpraySprite = -1;


        public IvyLeaf(Vector3 position, Vector3 axis, Vector3 normal, Vector3 wallNormal, float size, int sprite,
            float sway, float openness, float random, float fadeOrder)
        {
            Position = position;
            Axis = axis;
            Normal = normal;
            WallNormal = wallNormal;
            Size = size;
            Sprite = sprite;
            Sway = sway;
            Openness = openness;
            Random = random;
            FadeOrder = fadeOrder;
        }

        /// <summary>Where the petiole meets the vine.</summary>
        public Vector3 Position { get; }

        /// <summary>Unit vector from the petiole to the tip.</summary>
        public Vector3 Axis { get; }

        /// <summary>Unit normal of the leaf blade, perpendicular to <see cref="Axis"/>.</summary>
        public Vector3 Normal { get; }

        /// <summary>Outward normal of the wall the vine grows on.</summary>
        public Vector3 WallNormal { get; }

        /// <summary>Length from petiole to tip, in metres.</summary>
        public float Size { get; }

        /// <summary>Index into <see cref="FoliageAtlas.IvyLeaves"/>, or <see cref="SpraySprite"/>.</summary>
        public int Sprite { get; }

        /// <summary>How loosely the leaf hangs, 0 (pressed to the wall) .. 1 (end of a free strand).</summary>
        public float Sway { get; }

        /// <summary>Sky openness at the leaf, 0..1, as the walls store it.</summary>
        public float Openness { get; }

        public float Random { get; }

        /// <summary>Place in the thinning order, 0 (first to disappear with distance) .. 1.</summary>
        public float FadeOrder { get; }

        public bool IsSpray => Sprite < 0;
    }
}
