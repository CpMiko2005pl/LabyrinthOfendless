using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>Where a vignette lies: a dead end of a region, its back wall, and how it is laid out.</summary>
    public readonly struct VignetteSite
    {
        public VignetteSite(long id, Vector2Int region, Vector2Int node, MazeDirection wall, VignetteKind kind, bool mirrored, int days)
        {
            Id = id;
            Region = region;
            Node = node;
            Wall = wall;
            Kind = kind;
            Mirrored = mirrored;
            Days = days;
        }

        /// <summary>The same for the same world seed, region, version and node, on every machine.</summary>
        public long Id { get; }

        public Vector2Int Region { get; }

        /// <summary>The dead end.</summary>
        public Vector2Int Node { get; }

        /// <summary>Side of <see cref="Node"/> closed by the back wall, facing whoever walks in.</summary>
        public MazeDirection Wall { get; }

        public VignetteKind Kind { get; }

        /// <summary>The layout is flipped left for right.</summary>
        public bool Mirrored { get; }

        /// <summary>Days counted in chalk, where the vignette has a tally.</summary>
        public int Days { get; }

        /// <summary>The fragment the dead end lies in.</summary>
        public Vector2Int Fragment => new Vector2Int(Node.x / MazeMetrics.FragmentNodes, Node.y / MazeMetrics.FragmentNodes);

        /// <summary>The back wall face at the middle of the dead end, on the floor, in region space.</summary>
        public Vector3 WallFace(RegionData region)
        {
            return region.GetNodeCenter(Node) + MazeDirections.ToVector3(Wall) * (MazeMetrics.CellSize * 0.5f);
        }

        /// <summary>
        /// A point of the vignette's own frame (x along the wall, y up, z out of the wall) in
        /// region space.
        /// </summary>
        public Vector3 ToRegion(RegionData region, Vector3 local)
        {
            Vector3 outward = -MazeDirections.ToVector3(Wall);
            Vector3 right = Vector3.Cross(Vector3.up, outward);
            float x = Mirrored ? -local.x : local.x;
            return WallFace(region) + right * x + Vector3.up * local.y + outward * local.z;
        }

        /// <summary>The rotation of a piece with the given yaw, 0 facing out of the back wall.</summary>
        public Quaternion RotationOf(float yaw)
        {
            Vector3 outward = -MazeDirections.ToVector3(Wall);
            return Quaternion.LookRotation(outward, Vector3.up) * Quaternion.Euler(0f, Mirrored ? -yaw : yaw, 0f);
        }
    }
}
