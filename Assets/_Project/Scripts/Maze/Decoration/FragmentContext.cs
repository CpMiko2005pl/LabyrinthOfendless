using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Everything a decorator needs to dress one fragment: the region data, which part of it
    /// the fragment covers, where to parent new objects and a seed of its own.
    /// </summary>
    public readonly struct FragmentContext
    {
        public FragmentContext(RegionData region, Vector2Int coordinates, Transform root)
            : this(region, coordinates, root, null, false)
        {
        }

        public FragmentContext(RegionData region, Vector2Int coordinates, Transform root, Props.RegionDressing dressing, bool immediate)
        {
            Region = region;
            Coordinates = coordinates;
            Root = root;
            Dressing = dressing;
            Immediate = immediate;
            NodeRange = region.GetFragmentNodeRange(coordinates.x, coordinates.y);
            TileRange = region.GetFragmentTileRange(coordinates.x, coordinates.y);
            Seed = region.GetFragmentSeed(coordinates.x, coordinates.y);
        }

        /// <summary>The whole region; decorators may look across the fragment's borders.</summary>
        public RegionData Region { get; }

        /// <summary>The planned chamber dressing of the region, or null when it was not planned ahead.</summary>
        public Props.RegionDressing Dressing { get; }

        /// <summary>
        /// True when the decoration must be complete when <c>Decorate</c> returns (tests and
        /// tools); otherwise decorators are expected to spread their work over frames.
        /// </summary>
        public bool Immediate { get; }

        /// <summary>Fragment coordinates inside the region.</summary>
        public Vector2Int Coordinates { get; }

        /// <summary>Nodes covered by the fragment.</summary>
        public RectInt NodeRange { get; }

        /// <summary>Tiles owned by the fragment; every tile of the region belongs to exactly one.</summary>
        public RectInt TileRange { get; }

        /// <summary>
        /// Parent for everything the decorator creates. Its origin is the fragment's minimum
        /// corner, and the fragment's Walls and Ground objects are already its children. The
        /// object is reused for another fragment after <c>Release</c>, so nothing may stay on it.
        /// </summary>
        public Transform Root { get; }

        /// <summary>Seed for this fragment's random choices; stable for a given world seed.</summary>
        public int Seed { get; }

        /// <summary>
        /// Converts a position in region space (what <see cref="RegionData"/> returns) to the
        /// local space of <see cref="Root"/>.
        /// </summary>
        public Vector3 RegionToLocal(Vector3 regionPosition)
        {
            return regionPosition - Region.GetFragmentOrigin(Coordinates.x, Coordinates.y);
        }
    }
}
