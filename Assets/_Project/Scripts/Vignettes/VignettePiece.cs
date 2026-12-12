using LabyrinthOfEndless.Maze.Decoration.Props;
using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>What one piece of a vignette is.</summary>
    public enum VignettePieceKind
    {
        /// <summary>A prop of the world's prop set (<see cref="PropKind"/>).</summary>
        Prop,

        /// <summary>The lying skeleton (Models/Props/Generated/remains).</summary>
        Skeleton,

        /// <summary>The remains sitting against a wall.</summary>
        Seated,

        /// <summary>One round of ammunition the player can pick up.</summary>
        Ammo,

        /// <summary>Chalk tally marks on the back wall; <see cref="VignettePiece.Count"/> strokes.</summary>
        Tally,
    }

    /// <summary>
    /// One piece of a vignette, placed in the dead end's own frame: x runs along the back wall
    /// (to the right of someone standing with their back to it), y up from the floor, z out from the wall
    /// face into the dead end. A yaw of 0 turns the piece's +Z away from the back wall, as the
    /// props hung on walls expect; the piece's origin is on the floor (or at the bottom of a
    /// hanging prop).
    /// </summary>
    public readonly struct VignettePiece
    {
        public VignettePiece(VignettePieceKind kind, PropKind prop, Vector3 local, float yaw, float scale = 1f, int count = 0, float tilt = 0f)
        {
            Kind = kind;
            Prop = prop;
            Local = local;
            Yaw = yaw;
            Scale = scale;
            Count = count;
            Tilt = tilt;
        }

        public VignettePieceKind Kind { get; }

        /// <summary>The prop shown, for <see cref="VignettePieceKind.Prop"/>.</summary>
        public PropKind Prop { get; }

        public Vector3 Local { get; }

        /// <summary>Degrees about the vertical, 0 facing out of the back wall.</summary>
        public float Yaw { get; }

        /// <summary>Degrees about the piece's own forward axis: a prop knocked over on its side.</summary>
        public float Tilt { get; }

        public float Scale { get; }

        /// <summary>Strokes of a tally.</summary>
        public int Count { get; }

        public static VignettePiece Of(PropKind prop, float x, float y, float z, float yaw, float scale = 1f, float tilt = 0f)
        {
            return new VignettePiece(VignettePieceKind.Prop, prop, new Vector3(x, y, z), yaw, scale, 0, tilt);
        }

        /// <summary>
        /// The skeleton or the seated remains; a yaw of 0 points the skeleton's head, or the
        /// seated one's face, out of the back wall.
        /// </summary>
        public static VignettePiece Body(VignettePieceKind kind, float x, float y, float z, float yaw)
        {
            return new VignettePiece(kind, default, new Vector3(x, y, z), yaw);
        }
    }
}
