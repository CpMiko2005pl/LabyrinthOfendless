using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Catwalks
{
    /// <summary>
    /// Plans the hunters' catwalks of a region of the Hunter Quarter. Every deck the dressing put on a
    /// wall crown (gpt3's Walk and Break) is grown along its straight wall, slab by slab over the
    /// pillars between, into one continuous run on the same side of the wall: level spans where the
    /// crowns are level, ramps where the next slab is up to <see cref="MaxRise"/> higher or lower,
    /// and an end where the wall turns, a taller pillar or crossing wall stands in the way, the crown
    /// steps too much or another deck holds the far side. A run ends clean or broken off. Each run
    /// gets its ground: the ladder of a scaffold under it, else one leaned against a pillar of the
    /// run, and on longer runs a second, sometimes on the far side of the wall, so the hunters cross
    /// over. Runs shorter than <see cref="MinSlabs"/> slabs or with no ladder stay decoration.
    /// A pure function of the generated region.
    /// </summary>
    public static class CatwalkPlanner
    {
        /// <summary>The kind field of the spot id (0 enemies, 1 loot, 2 hideouts, 3 notes, 4 bell lines, 8 cages, 9 raven perches).</summary>
        public const int SpotKind = 10;

        /// <summary>A run covers at least this many slabs (two slabs and the pillar between: 10 m).</summary>
        public const int MinSlabs = 2;

        /// <summary>A run grows at most this many slabs in all.</summary>
        public const int MaxSlabs = 6;

        /// <summary>The highest step between neighbouring crowns that a ramp takes.</summary>
        public const float MaxRise = 1f;

        /// <summary>Share of ends stopped by length (not by the wall) that are broken off.</summary>
        public const float BrokenChance = 0.5f;

        /// <summary>Share of second ladders that stand on the far side of the wall.</summary>
        public const float OverWallChance = 0.6f;

        /// <summary>A ladder keeps this gap to every prop of the dressing.</summary>
        public const float LadderClearance = 0.25f;

        /// <summary>At most this many runs in a region of 64 x 64 nodes (about one in five fragments).</summary>
        public const int MaxRuns = 14;

        /// <summary>The decks two runs grow from are at least this far apart.</summary>
        public const float RunSpacing = 36f;

        private const int Salt = 0x43415457; // "CATW"

        /// <summary>Retry a failed worker once. Never turn a failure into an empty plan.</summary>
        public static List<CatwalkRun> PlanWithRetry(RegionBundle bundle,
            System.Func<RegionBundle, List<CatwalkRun>> build, out System.Exception firstFailure)
        {
            firstFailure = null;
            try
            {
                return build(bundle);
            }
            catch (System.Exception failure)
            {
                firstFailure = failure;
                return build(bundle);
            }
        }

        /// <summary>The runs of one region, in the order of their seed decks.</summary>
        public static List<CatwalkRun> Plan(RegionBundle bundle)
        {
            return bundle == null || bundle.Dressing == null
                ? new List<CatwalkRun>()
                : Plan(bundle.Region, bundle.Dressing.Props);
        }

        public static List<CatwalkRun> Plan(RegionData region, IReadOnlyList<PropPlacement> props)
        {
            var runs = new List<CatwalkRun>();
            if (region == null || props == null || region.Land != LandKind.HunterQuarter)
            {
                return runs;
            }

            var walls = new WallMap(region);
            var claims = new Dictionary<Vector2Int, Claim>();
            var scaffolds = new Dictionary<(Vector2Int, int), PropPlacement>();
            var seeds = new List<Claim>();
            for (int i = 0; i < props.Count; i++)
            {
                PropPlacement prop = props[i];
                if (IsDeck(prop.Kind) && walls.TryLocate(prop.Position, prop.Rotation, out Line line, out int along))
                {
                    var claim = new Claim(prop, line, along);
                    Vector2Int tile = line.Tile(along);
                    if (!claims.ContainsKey(tile))
                    {
                        claims.Add(tile, claim);
                        if (prop.Kind != PropKind.HunterBend)
                        {
                            seeds.Add(claim);
                        }
                    }
                }
                else if ((prop.Kind == PropKind.HunterScaffold || prop.Kind == PropKind.HunterLowScaffold)
                         && walls.TryLocate(prop.Position + prop.Rotation * Vector3.forward * ScaffoldToDeck, prop.Rotation, out Line under, out int slab))
                {
                    scaffolds[(under.Tile(slab), under.Side)] = prop;
                }
            }

            int seed = MazeHash.Combine(region.Seed, Salt);
            // The dressing puts a deck on hundreds of crowns: the runs grow from a few, picked in an
            // order of the region's own so they spread over it.
            var order = new List<(float key, int index)>(seeds.Count);
            for (int i = 0; i < seeds.Count; i++)
            {
                Vector2Int tile = seeds[i].Line.Tile(seeds[i].Along);
                order.Add((MazeHash.Value01(seed, tile.x, tile.y), i));
            }

            order.Sort((a, b) => a.key != b.key ? a.key.CompareTo(b.key) : a.index.CompareTo(b.index));
            var used = new HashSet<Vector2Int>();
            var starts = new List<Vector3>();
            for (int k = 0; k < order.Count && runs.Count < MaxRuns; k++)
            {
                Claim start = seeds[order[k].index];
                Vector3 at = start.Prop.Position;
                bool crowded = false;
                foreach (Vector3 other in starts)
                {
                    crowded |= (other - at).sqrMagnitude < RunSpacing * RunSpacing;
                }

                if (crowded)
                {
                    continue;
                }

                Vector2Int startTile = start.Line.Tile(start.Along);
                if (used.Contains(startTile))
                {
                    continue;
                }

                CatwalkRun run = Grow(region, walls, props, claims, scaffolds, used, start, seed);
                if (run != null)
                {
                    runs.Add(run);
                    starts.Add(at);
                }
            }

            // Back into the order of the wall tiles, so the list reads the same however it was found.
            runs.Sort((a, b) => a.Id.CompareTo(b.Id));
            return runs;
        }

        /// <summary>The run's identity: a region rebuilt by the Shift has new runs.</summary>
        public static long IdOf(RegionData region, Vector2Int tile)
        {
            int index = tile.y * region.TilesX + tile.x;
            long id = ((long)(region.Coordinates.x & 0xFFFFF) << 44)
                | ((long)(region.Coordinates.y & 0xFFFFF) << 24)
                | ((long)SpotKind << 20)
                | (uint)(index & 0xFFFFF);
            return WorldLayout.VersionedId(id, region.Version);
        }

        private static bool IsDeck(PropKind kind)
        {
            return kind == PropKind.HunterWalk || kind == PropKind.HunterBreak || kind == PropKind.HunterBend;
        }

        // The scaffold stands 0.94 m into the corridor from the wall face; its crown deck is 1.21 m behind it.
        private const float ScaffoldToDeck = -(0.94f + CatwalkShape.DeckInset);

        private static CatwalkRun Grow(RegionData region, WallMap walls, IReadOnlyList<PropPlacement> props,
            Dictionary<Vector2Int, Claim> claims, Dictionary<(Vector2Int, int), PropPlacement> scaffolds,
            HashSet<Vector2Int> used, Claim start, int seed)
        {
            Line line = start.Line;
            Vector2Int startTile = line.Tile(start.Along);
            int budget = MaxSlabs - 1;
            int wantBack = 1 + (int)(MazeHash.Value01(seed, startTile.x, startTile.y, 1) * (budget + 0.999f));
            int wantForward = 1 + (int)(MazeHash.Value01(seed, startTile.x, startTile.y, 2) * (budget + 0.999f));

            // A broken deck of the dressing ends the run on its ragged side.
            int brokenSide = start.Prop.Kind == PropKind.HunterBreak ? BrokenDirection(start.Prop.Rotation, start.Prop.Scale, line) : 0;
            var slabs = new List<int> { start.Along };
            var kinds = new List<PropKind?> { start.Prop.Kind };
            bool[] blocked = new bool[2];
            for (int pass = 0; pass < 2; pass++)
            {
                int direction = pass == 0 ? -1 : 1;
                int want = Mathf.Min(direction < 0 ? wantBack : wantForward, MaxSlabs - slabs.Count);
                if (brokenSide == direction)
                {
                    continue;
                }

                int at = start.Along;
                for (int step = 0; step < want; step++)
                {
                    int next = at + 2 * direction;
                    if (!walls.CanStep(line, at, next, out bool stop))
                    {
                        blocked[pass] = true;
                        break;
                    }

                    Vector2Int tile = line.Tile(next);
                    PropKind? kind = null;
                    if (claims.TryGetValue(tile, out Claim other))
                    {
                        // A deck on the far side, a T-deck or one already in a run: stop before it.
                        if (other.Line.Side != line.Side || other.Prop.Kind == PropKind.HunterBend || used.Contains(tile))
                        {
                            blocked[pass] = true;
                            break;
                        }

                        kind = other.Prop.Kind;
                        if (kind == PropKind.HunterBreak && BrokenDirection(other.Prop.Rotation, other.Prop.Scale, line) != direction)
                        {
                            // Its ragged end faces us: it cannot be joined.
                            blocked[pass] = true;
                            break;
                        }
                    }

                    if (direction < 0)
                    {
                        slabs.Insert(0, next);
                        kinds.Insert(0, kind);
                    }
                    else
                    {
                        slabs.Add(next);
                        kinds.Add(kind);
                    }

                    at = next;
                    if (kind == PropKind.HunterBreak || stop)
                    {
                        blocked[pass] = true;
                        break;
                    }
                }
            }

            if (slabs.Count < MinSlabs)
            {
                return null;
            }

            var run = new CatwalkRun(IdOf(region, line.Tile(slabs[0])), region.Coordinates,
                (int)MazeHash.Hash(seed, startTile.x, startTile.y, 3), line.AlongX, line.Index, line.Side);
            run.SlabCount = slabs.Count;
            Quaternion facing = line.Facing;
            Vector3 alongAxis = line.AlongAxis;

            // Broken ends: the dressing's Break decks, or an end the length stopped, if the slab is ours.
            bool breakFirst = kinds[0] == PropKind.HunterBreak
                || (kinds[0] == null && !blocked[0] && MazeHash.Value01(seed, startTile.x, startTile.y, 4) < BrokenChance);
            bool breakLast = kinds[slabs.Count - 1] == PropKind.HunterBreak
                || (kinds[slabs.Count - 1] == null && !blocked[1] && MazeHash.Value01(seed, startTile.x, startTile.y, 5) < BrokenChance);
            run.BrokenStart = breakFirst;
            run.BrokenEnd = breakLast;

            for (int i = 0; i < slabs.Count; i++)
            {
                int along = slabs[i];
                Vector2Int tile = line.Tile(along);
                used.Add(tile);
                float height = region.GetWallHeight(tile.x, tile.y);
                float middle = MazeMetrics.TileCenter(along);
                Vector3 a = line.Point(middle - CatwalkShape.SlabLength * 0.5f, height);
                Vector3 b = line.Point(middle + CatwalkShape.SlabLength * 0.5f, height);
                CatwalkPiece piece = kinds[i] != null ? CatwalkPiece.Existing : CatwalkPiece.Deck;
                bool mirrored = false;
                if (kinds[i] == null && ((i == 0 && breakFirst) || (i == slabs.Count - 1 && breakLast)))
                {
                    piece = CatwalkPiece.Broken;
                    // The model breaks off toward its local -x; mirror it when the run ends the other way.
                    int outward = i == 0 ? -1 : 1;
                    mirrored = Vector3.Dot(facing * Vector3.right * BrokenLocalX, alongAxis) * outward < 0f;
                }

                run.Segments.Add(new CatwalkSegment(piece, tile, a, b, facing, mirrored));
                if (i + 1 < slabs.Count)
                {
                    Vector2Int pillar = line.Tile(along + 1);
                    float nextHeight = region.GetWallHeight(line.Tile(slabs[i + 1]).x, line.Tile(slabs[i + 1]).y);
                    Vector3 from = line.Point(middle + CatwalkShape.SlabLength * 0.5f, height);
                    Vector3 to = line.Point(middle + CatwalkShape.SlabLength * 0.5f + CatwalkShape.PillarLength, nextHeight);
                    run.Segments.Add(new CatwalkSegment(Mathf.Abs(nextHeight - height) < 0.01f ? CatwalkPiece.Span : CatwalkPiece.Ramp,
                        pillar, from, to, facing, false));
                }
            }

            PlaceLadders(region, walls, props, scaffolds, run, line, slabs, seed, startTile);
            if (run.Ladders.Count == 0)
            {
                foreach (int along in slabs)
                {
                    used.Remove(line.Tile(along));
                }

                return null;
            }

            CatwalkSegment centre = run.Segments[run.Segments.Count / 2];
            run.Lookout = centre.Middle + Vector3.up * CatwalkShape.SurfaceRise;
            CollectFragments(region, run);
            return run;
        }

        private static void PlaceLadders(RegionData region, WallMap walls, IReadOnlyList<PropPlacement> props,
            Dictionary<(Vector2Int, int), PropPlacement> scaffolds, CatwalkRun run, Line line, List<int> slabs, int seed, Vector2Int startTile)
        {
            // A scaffold under the run comes with its own ladder.
            for (int i = 0; i < slabs.Count; i++)
            {
                Vector2Int tile = line.Tile(slabs[i]);
                if (scaffolds.TryGetValue((tile, line.Side), out PropPlacement scaffold))
                {
                    float height = region.GetWallHeight(tile.x, tile.y);
                    Vector3 rail = scaffold.Position + scaffold.Rotation * Vector3.Scale(ScaffoldLadder, scaffold.Scale);
                    Vector3 foot = rail + line.Facing * Vector3.forward * CatwalkShape.LadderApproach;
                    Vector3 landing = line.Point(line.AlongOf(rail), height + CatwalkShape.SurfaceRise);
                    run.Ladders.Add(new CatwalkLadder(new Vector3(foot.x, 0f, foot.z), new Vector3(rail.x, height, rail.z), landing,
                        line.Facing, true, false));
                    break;
                }
            }

            // Level pillars of the run, whose crown is the deck's foot, in an order of the run's own.
            var pillars = new List<int>();
            for (int i = 0; i + 1 < slabs.Count; i++)
            {
                CatwalkSegment span = run.Segments[2 * i + 1];
                Vector2Int tile = line.Tile(slabs[i] + 1);
                if (span.Piece == CatwalkPiece.Span && Mathf.Abs(region.GetWallHeight(tile.x, tile.y) - span.Start.y) < 0.01f)
                {
                    pillars.Add(slabs[i] + 1);
                }
            }

            if (pillars.Count == 0)
            {
                return;
            }

            int first = (int)(MazeHash.Value01(seed, startTile.x, startTile.y, 6) * pillars.Count) % pillars.Count;
            if (run.Ladders.Count == 0)
            {
                for (int k = 0; k < pillars.Count && run.Ladders.Count == 0; k++)
                {
                    TryLadder(region, walls, props, run, line, pillars[(first + k) % pillars.Count], false);
                }
            }

            // A long run gets a second way down at the other end, sometimes over the wall.
            if (run.Ladders.Count == 1 && slabs.Count >= 3)
            {
                bool over = MazeHash.Value01(seed, startTile.x, startTile.y, 7) < OverWallChance;
                float onRun = line.AlongOf(run.Ladders[0].Foot);
                int far = pillars[0];
                float farGap = 0f;
                foreach (int pillar in pillars)
                {
                    float gap = Mathf.Abs(MazeMetrics.TileCenter(pillar) - onRun);
                    if (gap > farGap)
                    {
                        farGap = gap;
                        far = pillar;
                    }
                }

                if (farGap >= MazeMetrics.NodePitch && !TryLadder(region, walls, props, run, line, far, over) && over)
                {
                    TryLadder(region, walls, props, run, line, far, false);
                }
            }
        }

        private static bool TryLadder(RegionData region, WallMap walls, IReadOnlyList<PropPlacement> props, CatwalkRun run, Line line,
            int pillar, bool overWall)
        {
            int side = overWall ? -line.Side : line.Side;
            Vector2Int beside = line.Beside(pillar, side);
            if (!region.IsFloorTile(beside.x, beside.y) || !walls.IsQuietFloor(beside, side, line.AlongX))
            {
                return false;
            }

            float along = MazeMetrics.TileCenter(pillar);
            Vector2Int pillarTile = line.Tile(pillar);
            float crown = region.GetWallHeight(pillarTile.x, pillarTile.y);
            Vector3 face = line.Face(along, side, 0f);
            Vector3 outward = line.Normal(side);
            Quaternion rotation = Quaternion.LookRotation(outward);
            Vector3 footRail = face + outward * CatwalkShape.LadderBase;
            var footprint = PropFootprint.FromBox(face + outward * (CatwalkShape.LadderBase * 0.5f + 0.2f) + Vector3.up,
                rotation, new Vector3(CatwalkShape.LadderWidth + 0.2f, 2f, CatwalkShape.LadderBase + 0.4f));
            float reach = footprint.BoundingRadius + LadderClearance;
            for (int i = 0; i < props.Count; i++)
            {
                PropFootprint other = props[i].Footprint;
                if ((other.Center - footprint.Center).sqrMagnitude < (reach + other.BoundingRadius) * (reach + other.BoundingRadius)
                    && other.Overlaps(footprint, LadderClearance))
                {
                    return false;
                }
            }

            // The deck's middle line lies inside the corridor-side face; over the wall the ladder tops
            // out on the bare crown and the climber walks across to the deck.
            Vector3 top = overWall
                ? new Vector3(face.x, crown, face.z)
                : line.Face(along, side, crown) + outward * CatwalkShape.LadderTopOut;
            Vector3 landing = line.Point(along, crown + CatwalkShape.SurfaceRise);
            Vector3 foot = footRail + outward * CatwalkShape.LadderApproach;
            run.Ladders.Add(new CatwalkLadder(new Vector3(foot.x, 0f, foot.z), top, landing, rotation, false, overWall));
            return true;
        }

        private static void CollectFragments(RegionData region, CatwalkRun run)
        {
            void Add(Vector3 point)
            {
                var fragment = new Vector2Int(
                    Mathf.Clamp(MazeMetrics.WorldToNode(point.x) / MazeMetrics.FragmentNodes, 0, (region.NodesX - 1) / MazeMetrics.FragmentNodes),
                    Mathf.Clamp(MazeMetrics.WorldToNode(point.z) / MazeMetrics.FragmentNodes, 0, (region.NodesY - 1) / MazeMetrics.FragmentNodes));
                if (!run.Fragments.Contains(fragment))
                {
                    run.Fragments.Add(fragment);
                }
            }

            foreach (CatwalkSegment segment in run.Segments)
            {
                Add(segment.Start);
                Add(segment.End);
            }

            foreach (CatwalkLadder ladder in run.Ladders)
            {
                Add(ladder.Foot);
            }
        }

        /// <summary>
        /// Which way along the wall the ragged end of a Break deck turned by <paramref name="rotation"/> points.
        /// </summary>
        private static int BrokenDirection(Quaternion rotation, Vector3 scale, Line line)
        {
            float local = BrokenLocalX * Mathf.Sign(scale.x == 0f ? 1f : scale.x);
            return Vector3.Dot(rotation * Vector3.right * local, line.AlongAxis) >= 0f ? 1 : -1;
        }

        /// <summary>The Break model's ragged end lies toward this sign of its local x.</summary>
        internal const float BrokenLocalX = -1f;

        /// <summary>The middle of the scaffold's ladder at its foot, in the model's frame before scaling.</summary>
        internal static readonly Vector3 ScaffoldLadder = new Vector3(0.96f, 0f, 1.0f);

        private readonly struct Claim
        {
            public Claim(PropPlacement prop, Line line, int along)
            {
                Prop = prop;
                Line = line;
                Along = along;
            }

            public PropPlacement Prop { get; }
            public Line Line { get; }
            public int Along { get; }
        }

        /// <summary>One side of one straight wall line: the strip <see cref="Index"/> across, decks over the corridor on <see cref="Side"/>.</summary>
        internal readonly struct Line
        {
            public Line(bool alongX, int index, int side)
            {
                AlongX = alongX;
                Index = index;
                Side = side;
            }

            public bool AlongX { get; }
            public int Index { get; }
            public int Side { get; }

            public Vector3 AlongAxis => AlongX ? Vector3.right : Vector3.forward;

            /// <summary>The turn of a deck on this side: forward toward the corridor.</summary>
            public Quaternion Facing => Quaternion.LookRotation(Normal(Side));

            public Vector3 Normal(int side) => (AlongX ? Vector3.forward : Vector3.right) * side;

            public Vector2Int Tile(int along) => AlongX ? new Vector2Int(along, Index) : new Vector2Int(Index, along);

            /// <summary>The tile beside a tile of the line, on <paramref name="side"/>.</summary>
            public Vector2Int Beside(int along, int side) => AlongX ? new Vector2Int(along, Index + side) : new Vector2Int(Index + side, along);

            /// <summary>The wall face on <paramref name="side"/> at <paramref name="along"/> metres, at height <paramref name="y"/>.</summary>
            public Vector3 Face(float along, int side, float y)
            {
                float across = side > 0 ? MazeMetrics.TileMax(Index) : MazeMetrics.TileMin(Index);
                return AlongX ? new Vector3(along, y, across) : new Vector3(across, y, along);
            }

            /// <summary>The deck's middle line at <paramref name="along"/> metres.</summary>
            public Vector3 Point(float along, float y)
            {
                return Face(along, Side, y) - Normal(Side) * CatwalkShape.DeckInset;
            }

            public float AlongOf(Vector3 point) => AlongX ? point.x : point.z;
        }

        /// <summary>What the planner asks of the walls.</summary>
        private sealed class WallMap
        {
            private readonly RegionData _region;

            public WallMap(RegionData region)
            {
                _region = region;
            }

            /// <summary>The wall line and slab of a deck the dressing placed at <paramref name="position"/>.</summary>
            public bool TryLocate(Vector3 position, Quaternion rotation, out Line line, out int along)
            {
                Vector3 forward = rotation * Vector3.forward;
                bool alongX = Mathf.Abs(forward.z) > Mathf.Abs(forward.x);
                int side = (alongX ? forward.z : forward.x) > 0f ? 1 : -1;
                // From the deck's middle back into the wall, to the middle of the strip.
                Vector3 inside = position - forward.normalized * (MazeMetrics.WallThickness * 0.5f - CatwalkShape.DeckInset);
                int across = MazeMetrics.WorldToTile(alongX ? inside.z : inside.x);
                along = MazeMetrics.WorldToTile(alongX ? inside.x : inside.z);
                line = new Line(alongX, across, side);
                Vector2Int tile = line.Tile(along);
                return MazeMetrics.IsWallStrip(across) && !MazeMetrics.IsWallStrip(along) && _region.IsWallTile(tile.x, tile.y);
            }

            /// <summary>
            /// May the run go on from slab <paramref name="from"/> over the pillar to slab <paramref name="to"/>?
            /// <paramref name="stop"/> is set when it may but must end there (the line leaves the region next).
            /// </summary>
            public bool CanStep(Line line, int from, int to, out bool stop)
            {
                stop = false;
                int lineTiles = line.AlongX ? _region.TilesX : _region.TilesY;
                int acrossTiles = line.AlongX ? _region.TilesY : _region.TilesX;
                if (to <= 0 || to >= lineTiles - 1 || line.Index <= 0 || line.Index >= acrossTiles - 1)
                {
                    return false;
                }

                int pillar = (from + to) / 2;
                Vector2Int a = line.Tile(from), p = line.Tile(pillar), b = line.Tile(to);
                if (!_region.IsWallTile(p.x, p.y) || !_region.IsWallTile(b.x, b.y))
                {
                    return false;
                }

                float ha = _region.GetWallHeight(a.x, a.y), hp = _region.GetWallHeight(p.x, p.y), hb = _region.GetWallHeight(b.x, b.y);
                if (Mathf.Abs(hb - ha) > MaxRise + 0.01f || hp > Mathf.Max(ha, hb) + 0.01f)
                {
                    return false;
                }

                // A wall crossing on the deck's side would cut through the overhang.
                Vector2Int crossing = line.Beside(pillar, line.Side);
                if (_region.IsWallTile(crossing.x, crossing.y))
                {
                    return false;
                }

                // Over the next slab's corridor: open floor, no hideout roof.
                Vector2Int under = line.Beside(to, line.Side);
                if (!_region.IsFloorTile(under.x, under.y) || IsHideoutTile(under))
                {
                    return false;
                }

                stop = to - 2 <= 0 || to + 2 >= lineTiles - 1;
                return true;
            }

            /// <summary>Floor beside the wall where a ladder may stand: not a hideout, gate or chamber doorway.</summary>
            public bool IsQuietFloor(Vector2Int tile, int side, bool alongX)
            {
                if (tile.x <= 1 || tile.y <= 1 || tile.x >= _region.TilesX - 2 || tile.y >= _region.TilesY - 2 || IsHideoutTile(tile))
                {
                    return false;
                }

                // The strip next to a pillar: the two cells it joins must both be open corridor.
                Vector2Int step = alongX ? new Vector2Int(1, 0) : new Vector2Int(0, 1);
                return _region.IsFloorTile(tile.x - step.x, tile.y - step.y) && _region.IsFloorTile(tile.x + step.x, tile.y + step.y);
            }

            private bool IsHideoutTile(Vector2Int tile)
            {
                int x = Mathf.Clamp((tile.x - 1) >> 1, 0, _region.NodesX - 1);
                int y = Mathf.Clamp((tile.y - 1) >> 1, 0, _region.NodesY - 1);
                return _region.IsHideout(x, y);
            }
        }
    }
}
