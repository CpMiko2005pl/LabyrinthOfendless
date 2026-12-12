using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration.Props;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>
    /// How each vignette is laid out, piece by piece, in the dead end's frame
    /// (<see cref="VignettePiece"/>): the back wall at z = 0, the floor of the dead end from
    /// x = -2 to 2 and z = 0 to 4, its open side at z = 4. The layouts are made by hand; a site
    /// only mirrors them and picks the number of days counted.
    /// </summary>
    public static class VignetteCatalog
    {
        /// <summary>Half the width of a dead end's floor, metres (MazeMetrics.CellSize / 2).</summary>
        public const float HalfWidth = 2f;

        /// <summary>Depth of a dead end's floor from its back wall, metres.</summary>
        public const float Depth = 4f;

        /// <summary>Kinds there are, in order.</summary>
        public const int KindCount = 5;

        private static readonly VignettePiece[] s_chained =
        {
            // Two manacles on the wall at shoulder height, the prisoner lying under them.
            VignettePiece.Of(PropKind.ChainManacle, -0.32f, 1.05f, 0.06f, -8f),
            VignettePiece.Of(PropKind.ChainManacle, 0.34f, 1.12f, 0.06f, 12f),
            // Head to the wall, under the manacles; the skeleton's origin is under its pelvis.
            VignettePiece.Body(VignettePieceKind.Skeleton, 0.05f, 0f, 0.95f, 180f),
            VignettePiece.Of(PropKind.Femur, 1.15f, 0f, 1.45f, 38f),
            VignettePiece.Of(PropKind.Rib, 0.85f, 0f, 1.75f, 120f),
            VignettePiece.Of(PropKind.BonesPile, -1.3f, 0f, 0.55f, 150f),
        };

        private static readonly VignettePiece[] s_lastCamp =
        {
            VignettePiece.Of(PropKind.FirePit, -0.1f, 0f, 2.3f, 20f),
            // One sat against the wall by the fire; the other died in his sleep on the bedroll.
            VignettePiece.Body(VignettePieceKind.Seated, -1.0f, 0f, 0.02f, 25f),
            VignettePiece.Body(VignettePieceKind.Skeleton, 1.3f, 0.08f, 1.05f, 180f),
            VignettePiece.Of(PropKind.Bedroll, 1.3f, 0f, 1.1f, 90f),
            VignettePiece.Of(PropKind.CookingPot, -1.1f, 0f, 2.05f, 40f),
            new VignettePiece(VignettePieceKind.Ammo, default, new UnityEngine.Vector3(-0.35f, 0f, 0.95f), 25f),
        };

        private static readonly VignettePiece[] s_countingDays =
        {
            VignettePiece.Body(VignettePieceKind.Seated, 0.7f, 0f, 0.02f, -8f),
            VignettePiece.Of(PropKind.Lantern, 1.3f, 0f, 0.5f, 35f),
            VignettePiece.Of(PropKind.BedrollRolled, -0.75f, 0f, 0.3f, 3f),
            VignettePiece.Of(PropKind.Bucket, -1.45f, 0f, 0.7f, 60f, 1f, 80f),
            new VignettePiece(VignettePieceKind.Tally, default, new UnityEngine.Vector3(-0.15f, 1.42f, 0f), 0f, 1f, 17),
        };

        private static readonly VignettePiece[] s_caged =
        {
            VignettePiece.Of(PropKind.CageFallen, 0.15f, 0f, 1.7f, 68f),
            VignettePiece.Of(PropKind.BonesPile, 0.2f, 0.05f, 1.65f, 15f),
            VignettePiece.Of(PropKind.Chain, -0.25f, 1.75f, 0.05f, 0f),
            VignettePiece.Of(PropKind.Skull, -0.95f, 0f, 2.5f, 140f),
            VignettePiece.Of(PropKind.Femur, 1.25f, 0f, 2.9f, -20f),
            VignettePiece.Of(PropKind.Rib, -0.6f, 0f, 1.2f, 75f),
        };

        private static readonly VignettePiece[] s_barricade =
        {
            // Crates dragged across the way in, a barrel at the end, one crate pushed aside (a gap
            // of about 0.75 m, so the player gets in); behind them the one who held out.
            VignettePiece.Of(PropKind.CrateLarge, -1.15f, 0f, 3.2f, 8f),
            VignettePiece.Of(PropKind.Crate, -1.1f, 0.46f, 3.18f, -14f),
            VignettePiece.Of(PropKind.Crate, 0.66f, 0f, 3.05f, -32f),
            VignettePiece.Of(PropKind.Barrel, 1.5f, 0f, 3.35f, 30f),
            VignettePiece.Body(VignettePieceKind.Seated, -0.35f, 0f, 0.02f, 4f),
            VignettePiece.Of(PropKind.OilLamp, 0.45f, 0f, 0.55f, 70f, 1f, 88f),
            VignettePiece.Of(PropKind.Femur, 1.0f, 0f, 1.3f, -35f),
        };

        public static IReadOnlyList<VignettePiece> Pieces(VignetteKind kind)
        {
            switch (kind)
            {
                case VignetteKind.Chained: return s_chained;
                case VignetteKind.LastCamp: return s_lastCamp;
                case VignetteKind.CountingDays: return s_countingDays;
                case VignetteKind.Caged: return s_caged;
                default: return s_barricade;
            }
        }
    }
}
