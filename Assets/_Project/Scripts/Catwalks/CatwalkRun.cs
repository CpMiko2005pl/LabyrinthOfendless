using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Catwalks
{
    /// <summary>What stands on one stretch of a catwalk run.</summary>
    public enum CatwalkPiece
    {
        /// <summary>A deck the dressing already put on this slab (gpt3's Walk): only walked on and collided with.</summary>
        Existing,

        /// <summary>A 4 m deck on a wall slab, built by the run (the Walk model).</summary>
        Deck,

        /// <summary>A 4 m deck that ends broken off over the next pillar (the Break model).</summary>
        Broken,

        /// <summary>A 2 m deck over a pillar, level.</summary>
        Span,

        /// <summary>A 2 m deck over a pillar between slabs of different heights.</summary>
        Ramp,
    }

    /// <summary>
    /// One stretch of a run, in region space. <see cref="Start"/> and <see cref="End"/> are on the
    /// middle line of the deck at the foot of the deck (the crown of the wall under it); the walking
    /// surface is <see cref="CatwalkShape.SurfaceRise"/> above.
    /// </summary>
    public readonly struct CatwalkSegment
    {
        public CatwalkSegment(CatwalkPiece piece, Vector2Int tile, Vector3 start, Vector3 end, Quaternion rotation, bool mirrored)
        {
            Piece = piece;
            Tile = tile;
            Start = start;
            End = end;
            Rotation = rotation;
            Mirrored = mirrored;
        }

        public CatwalkPiece Piece { get; }

        /// <summary>The wall tile it stands on.</summary>
        public Vector2Int Tile { get; }

        public Vector3 Start { get; }

        public Vector3 End { get; }

        /// <summary>The model's turn: its forward is toward the corridor the run overhangs.</summary>
        public Quaternion Rotation { get; }

        /// <summary>The model is mirrored along the wall (a broken end that points the other way).</summary>
        public bool Mirrored { get; }

        public Vector3 Middle => (Start + End) * 0.5f;

        public float Length => Vector3.Distance(new Vector3(Start.x, 0f, Start.z), new Vector3(End.x, 0f, End.z));

        public float Rise => End.y - Start.y;
    }

    /// <summary>
    /// A ladder from the floor of a corridor up to a run, in region space: either the one built into a
    /// scaffold of the dressing, or one the run leans against the wall itself.
    /// </summary>
    public readonly struct CatwalkLadder
    {
        public CatwalkLadder(Vector3 foot, Vector3 top, Vector3 landing, Quaternion rotation, bool scaffold, bool overWall)
        {
            Foot = foot;
            Top = top;
            Landing = landing;
            Rotation = rotation;
            Scaffold = scaffold;
            OverWall = overWall;
        }

        /// <summary>On the floor in front of the ladder, where a climber stands before going up.</summary>
        public Vector3 Foot { get; }

        /// <summary>Where the rails end at the top, against the wall face or the deck's edge.</summary>
        public Vector3 Top { get; }

        /// <summary>On the walking surface of the run, where the climber steps off.</summary>
        public Vector3 Landing { get; }

        /// <summary>The ladder's turn: its forward points from the wall to the climber.</summary>
        public Quaternion Rotation { get; }

        /// <summary>The ladder of a scaffold the dressing put up: nothing to build.</summary>
        public bool Scaffold { get; }

        /// <summary>On the far side of the wall: the climber crosses the bare crown to the deck.</summary>
        public bool OverWall { get; }

        public float Height => Top.y - Foot.y;
    }

    /// <summary>
    /// A continuous catwalk along the crown of one straight wall, over several slabs and the pillars
    /// between them, with at least one ladder down to a corridor. A pure plan of the region
    /// (<see cref="CatwalkPlanner"/>): the same on every visit for a world seed and region version.
    /// </summary>
    public sealed class CatwalkRun
    {
        internal CatwalkRun(long id, Vector2Int region, int seed, bool alongX, int line, int side)
        {
            Id = id;
            Region = region;
            Seed = seed;
            AlongX = alongX;
            Line = line;
            Side = side;
        }

        /// <summary>Stable identity in the <see cref="Core.WorldSpot.Id"/> layout, kind <see cref="CatwalkPlanner.SpotKind"/>.</summary>
        public long Id { get; }

        public Vector2Int Region { get; }

        public int Seed { get; }

        /// <summary>The wall runs along x (a row of tiles), else along z.</summary>
        public bool AlongX { get; }

        /// <summary>Index of the wall strip (even tile index across the wall).</summary>
        public int Line { get; }

        /// <summary>+1 or -1: the side of the wall whose corridor the decks overhang.</summary>
        public int Side { get; }

        public List<CatwalkSegment> Segments { get; } = new List<CatwalkSegment>();

        public List<CatwalkLadder> Ladders { get; } = new List<CatwalkLadder>();

        /// <summary>Fragments of the region the run touches; it stands only while all are loaded.</summary>
        public List<Vector2Int> Fragments { get; } = new List<Vector2Int>();

        /// <summary>Where a lookout keeps watch: the middle of the run, on the walking surface.</summary>
        public Vector3 Lookout { get; internal set; }

        /// <summary>The run ends broken off at its first or last segment.</summary>
        public bool BrokenStart { get; internal set; }

        public bool BrokenEnd { get; internal set; }

        public int SlabCount { get; internal set; }

        public float Length
        {
            get
            {
                float total = 0f;
                for (int i = 0; i < Segments.Count; i++)
                {
                    total += Segments[i].Length;
                }

                return total;
            }
        }
    }
}
