using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The dressing of Glebia (docs/krainy/glebia.md §3): obsidian shards at the wall
    /// feet, spike clusters in chamber corners and dead ends, a veined monolith or a
    /// cracked arch against a chamber wall now and then, flat black pools, and broken
    /// fragments hanging still over the wall tops.
    /// <para>
    /// Nothing hard blocks the way: in corridors the shards keep to one wall foot and
    /// the solid ones stay on the band's side of the 1.5 m lane (the shared
    /// <see cref="CorridorLane"/>, checked by CorridorFits the Popielisko way), the
    /// spike clusters and arches stand only in chambers and dead ends, the pools are
    /// flat and claim no box, and the floating clusters hang over the walls, never
    /// over the lane. The sheet's monoliths at gates have no place to stand: the gate
    /// nodes and their neighbours are kept clear for every land, so that rate is
    /// folded into the chambers.
    /// </para>
    /// </summary>
    public sealed partial class ChamberDresser
    {
        /// <summary>Width of the lane a straight corridor of Glebia keeps free of solid props, metres (sheet §3).</summary>
        public const float DeepLane = 1.5f;

        private const int DeepSalt = 0x474C4542;

        private bool InGlebia => _region.Land == Core.LandKind.Glebia;

        // The second look's three silhouettes of each landmark (muse26), drawn
        // from the dressing's own stream wherever the sheet calls for the kind.
        private PropKind DeepSpikeKind()
        {
            int pick = _rng.Range(0, 3);
            return pick == 0 ? PropKind.GlebiaSpikeCluster
                : pick == 1 ? PropKind.GlebiaSpikeFan
                : PropKind.GlebiaSpikeBroken;
        }

        private PropKind DeepMonolithKind()
        {
            int pick = _rng.Range(0, 3);
            return pick == 0 ? PropKind.GlebiaMonolith
                : pick == 1 ? PropKind.GlebiaMonolithLean
                : PropKind.GlebiaMonolithSplit;
        }

        // ---- Chambers ----

        // On top of what the chamber's kind brought: shards at the walls, spikes in a
        // corner, now and then a monolith, an arch or a black pool.
        private void DressDeepChamber()
        {
            bool start = _layout.Chamber.Kind == ChamberKind.Start;
            bool cistern = _layout.Chamber.Kind == ChamberKind.Cistern;

            AtWalls(PropKind.GlebiaShardSmall, _rng.Range(4, 9), 0.85f, 1.2f);

            // One to three tall shards, always at a wall (sheet §3).
            int shards = 1 + (_rng.Chance(0.6f) ? 1 : 0) + (_rng.Chance(0.35f) ? 1 : 0);
            AtWalls(PropKind.GlebiaShard, shards, 0.9f, 1.1f);

            if (start || cistern)
            {
                return;
            }

            if (_rng.Chance(0.40f))
            {
                InCorner(DeepSpikeKind(), RandomRange(0.95f, 1.05f));
            }

            if (_rng.Chance(0.15f))
            {
                DeepSlabAtWall(DeepMonolithKind());
            }

            if (_rng.Chance(0.20f))
            {
                DeepSlabAtWall(PropKind.GlebiaArch);
            }

            if (_rng.Chance(0.25f))
            {
                DeepPoolInChamber();
            }
        }

        // A tall slab against a chamber wall, its face (+Z) toward the room: the
        // monolith, or the arch with its back to the wall so it leads nowhere.
        private void DeepSlabAtWall(PropKind kind)
        {
            Vector3 size = PropCatalog.Get(kind).Size;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out _);
                var right = new Vector2(inward.y, -inward.x);
                float yaw = WallYaw(right) + RandomRange(-3f, 3f);
                Vector2 spot = edge + inward * (size.z * 0.5f + WallGap + 0.03f);
                if (TryAdd(kind, new Vector3(spot.x, 0f, spot.y), yaw, RandomRange(0.95f, 1.05f)))
                {
                    return;
                }
            }
        }

        // A black pool lying in the chamber: flat, with no box, so TryAdd only keeps
        // it inside the floor and clear of the other props.
        private void DeepPoolInChamber()
        {
            Vector3 size = PropCatalog.Get(PropKind.GlebiaPool).Size;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float scale = RandomRange(0.8f, 1.15f);
                Vector2 spot = RandomInterior(size.x * scale * 0.5f + 0.3f);
                if (TryAdd(PropKind.GlebiaPool, new Vector3(spot.x, 0f, spot.y), RandomYaw(), scale))
                {
                    return;
                }
            }
        }

        // ---- Corridors ----

        private void DressDeepCorridors()
        {
            for (int y = 0; y < _region.NodesY; y++)
            {
                for (int x = 0; x < _region.NodesX; x++)
                {
                    if (_region.GetChamberIndex(x, y) >= 0 || _region.IsHideout(x, y))
                    {
                        continue;
                    }

                    DressDeepNode(x, y);
                }
            }
        }

        private void DressDeepNode(int x, int y)
        {
            var node = new Vector2Int(x, y);
            if (IsKeptClear(node))
            {
                return;
            }

            _rng = new MazeRandom(MazeHash.Combine(_region.Seed, DeepSalt), x + y * _region.NodesX);
            _taken.Clear();
            _bandUsed = false;
            Vector3 centre3 = _region.GetNodeCenter(node);
            _cellCentre = new Vector2(centre3.x, centre3.z);

            int openMask = 0;
            int open = 0;
            for (int d = 0; d < 4; d++)
            {
                if (_region.IsOpen(x, y, (MazeDirection)d))
                {
                    openMask |= 1 << d;
                    open++;
                }
            }

            if (open == 4)
            {
                return;
            }

            // A dead end ends in spikes or an arch to nowhere, shards at its foot.
            if (open == 1)
            {
                if (_rng.Chance(0.25f))
                {
                    DeepAgainstClosedWall(DeepSpikeKind(), x, y, openMask);
                }
                else if (_rng.Chance(0.20f))
                {
                    DeepArchAtEnd(x, y, openMask);
                }

                int small = _rng.Range(1, 4);
                for (int i = 0; i < small; i++)
                {
                    DeepAgainstClosedWall(PropKind.GlebiaShardSmall, x, y, openMask);
                }

                return;
            }

            bool straight = open == 2 && (openMask == 0b0101 || openMask == 0b1010);
            if (straight)
            {
                Vector2 along = openMask == 0b0101 ? new Vector2(0f, 1f) : new Vector2(1f, 0f);
                _bandAcross = new Vector2(along.y, -along.x);
                _bandSide = _rng.Chance(0.5f) ? 1f : -1f;
                _bandUsed = true;
            }

            // Small shards in groups at one wall foot. The sheet's group of two to
            // five every 6 to 10 m, taken literally over a region's kilometres of
            // corridor, put some eight thousand shards in one region (measured,
            // muse13) against the roughly 4500 props of the other deep lands, so the
            // groups come sparser here: about one group every five nodes (30 m).
            if (_rng.Chance(0.20f))
            {
                int group = _rng.Range(2, 5);
                for (int i = 0; i < group; i++)
                {
                    DeepAgainstClosedWall(PropKind.GlebiaShardSmall, x, y, openMask);
                }
            }

            // A tall shard on its own, always at a wall; solid, so on a straight
            // corridor CorridorFits keeps it out of the lane. The sheet's one every
            // 12 to 20 m is thinned the same way, to about one every 30 m.
            if (_rng.Chance(0.18f))
            {
                DeepAgainstClosedWall(PropKind.GlebiaShard, x, y, openMask);
            }

            // A black pool in a dip of the corridor: flat and boxless, walked over.
            if (_rng.Chance(0.10f))
            {
                DeepPoolInCorridor();
            }
        }

        // The arch across the end of a dead end, its back to the end wall.
        private void DeepArchAtEnd(int x, int y, int openMask)
        {
            Vector3 size = PropCatalog.Get(PropKind.GlebiaArch).Size;
            for (int d = 0; d < 4; d++)
            {
                if ((openMask & (1 << d)) != 0 || IsHideoutFace(x, y, (MazeDirection)d))
                {
                    continue;
                }

                // The end wall is the closed face opposite the only opening: it is
                // the one the walker faces. Any closed face will do for the fitting;
                // TryPlaceDeep keeps the box inside the cell.
                Vector2 face = Out((MazeDirection)d);
                Vector2 along = new Vector2(-face.y, face.x);
                float scale = Mathf.Min(1f, (HalfCell * 2f - 0.3f) / size.x);
                float yaw = WallYaw(along);
                Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
                Vector3 scaled = size * scale;
                Vector2 spot = _cellCentre + face * (HalfCell - scaled.z * 0.5f - WallGap);
                if (TryPlaceDeep(PropKind.GlebiaArch, spot, rotation, scale, scaled, PropCatalog.Get(PropKind.GlebiaArch)))
                {
                    return;
                }
            }
        }

        private void DeepPoolInCorridor()
        {
            PropCatalog.Entry entry = PropCatalog.Get(PropKind.GlebiaPool);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float scale = RandomRange(0.75f, 0.9f);
                Vector3 size = entry.Size * scale;
                Quaternion rotation = Quaternion.Euler(0f, RandomYaw(), 0f);
                Vector2 spot = _cellCentre + new Vector2(RandomRange(-0.4f, 0.4f), RandomRange(-0.4f, 0.4f));
                if (TryPlaceDeep(PropKind.GlebiaPool, spot, rotation, scale, size, entry))
                {
                    return;
                }
            }
        }

        // A prop against one of the node's closed walls, never over a hideout's doorway.
        private void DeepAgainstClosedWall(PropKind kind, int x, int y, int openMask)
        {
            int first = _rng.Range(0, 4);
            for (int i = 0; i < 4; i++)
            {
                int d = (first + i) & 3;
                if ((openMask & (1 << d)) != 0 || IsHideoutFace(x, y, (MazeDirection)d))
                {
                    continue;
                }

                DeepAgainstWall(kind, Out((MazeDirection)d));
                return;
            }
        }

        // A prop standing against the wall in direction `face`, its long side along it.
        private void DeepAgainstWall(PropKind kind, Vector2 face)
        {
            PropCatalog.Entry entry = PropCatalog.Get(kind);
            Vector2 along = new Vector2(-face.y, face.x);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float scale = RandomRange(0.85f, 1.15f);
                Vector3 size = entry.Size * scale;
                bool longX = size.x >= size.z;
                float yaw = WallYaw(along) + (longX ? 0f : 90f) + RandomRange(-14f, 14f);
                Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
                Vector2 extents = PropFootprint.FromBox(Vector3.zero, rotation, size).AxisAlignedExtents;
                float depth = Mathf.Abs(face.x) > 0.5f ? extents.x : extents.y;
                float reach = Mathf.Max(0f, HalfCell - (Mathf.Abs(face.x) > 0.5f ? extents.y : extents.x) - 0.3f);
                Vector2 spot = _cellCentre + face * (HalfCell - depth - WallGap - 0.05f) + along * RandomRange(-reach, reach);
                if (TryPlaceDeep(kind, spot, rotation, scale, size, entry))
                {
                    return;
                }
            }
        }

        private bool TryPlaceDeep(PropKind kind, Vector2 spot, Quaternion rotation, float scale, Vector3 size, PropCatalog.Entry entry)
        {
            PropFootprint footprint = PropFootprint.FromBox(new Vector3(spot.x, size.y * 0.5f, spot.y), rotation, size);
            if (!CorridorFits(footprint, entry.Solid))
            {
                return false;
            }

            Place(kind, -1, new Vector3(spot.x, -entry.Sink * size.y, spot.y), rotation, Vector3.one * scale, size, footprint, entry.Solid);
            return true;
        }

        // ---- Over the wall tops ----

        // Broken fragments hanging still over the walls: one to two a region, the
        // pivot at the wall top plus 1.2 to 2.5 m (sheet §3), over the wall itself so
        // nothing of them is ever over the lane, and no collider in the walk space
        // (the kind is not solid). Dressed last, so their ground plan claims nothing
        // from the props below.
        //
        // The first look asked for none to two and drew each cluster's wall blindly
        // (24 tries of a random node and face): a third of all regions rolled a
        // count of zero outright, and gpt2's trial region was one of them (0 of
        // 4335 props, docs/proba-gry-2026-12-13.md). The fragments are the land's
        // only skyline, so every region gets at least one: the count is one to two
        // and, should the random tries all miss, a plain scan of the nodes from a
        // seed-drawn start finds the first wall that can hold one (muse26).
        private void DressFloatingClusters()
        {
            _rng = new MazeRandom(MazeHash.Combine(_region.Seed, DeepSalt), 0xF10A7);
            int count = _rng.Range(1, 3);
            for (int placed = 0; placed < count; placed++)
            {
                bool done = false;
                for (int attempt = 0; attempt < 48 && !done; attempt++)
                {
                    done = TryHangCluster(_rng.Range(0, _region.NodesX), _rng.Range(0, _region.NodesY), _rng.Range(0, 4));
                }

                if (done)
                {
                    continue;
                }

                int start = _rng.Range(0, _region.NodesX * _region.NodesY);
                for (int i = 0; i < _region.NodesX * _region.NodesY && !done; i++)
                {
                    int at = (start + i) % (_region.NodesX * _region.NodesY);
                    for (int d = 0; d < 4 && !done; d++)
                    {
                        done = TryHangCluster(at % _region.NodesX, at / _region.NodesX, d);
                    }
                }
            }
        }

        // Hangs one cluster over the closed face d of node (x, y); false when that
        // face is open, kept clear, or has no wall tile of any height under it.
        private bool TryHangCluster(int x, int y, int d)
        {
            if (_region.IsOpen(x, y, (MazeDirection)d) || IsKeptClear(new Vector2Int(x, y)))
            {
                return false;
            }

            Vector3 size = PropCatalog.Get(PropKind.GlebiaFloating).Size;
            Vector3 centre3 = _region.GetNodeCenter(x, y);
            Vector2 face = Out((MazeDirection)d);
            // A point over the middle of that wall, and the wall's own height there.
            Vector2 over = new Vector2(centre3.x, centre3.z) + face * (HalfCell + 1f);
            Vector2Int tile = _region.WorldToTile(new Vector3(over.x, 0f, over.y));
            if (!_region.IsWallTile(tile.x, tile.y))
            {
                return false;
            }

            float top = _region.GetWallHeight(tile.x, tile.y);
            if (top <= 0f)
            {
                return false;
            }

            float scale = RandomRange(0.9f, 1.1f);
            Vector3 scaled = size * scale;
            float pivot = top + RandomRange(1.2f, 2.5f);
            Quaternion rotation = Quaternion.Euler(
                RandomRange(-18f, 18f), RandomRange(0f, 360f), RandomRange(-18f, 18f));
            var position = new Vector3(over.x, pivot, over.y);
            PropFootprint footprint = PropFootprint.FromBox(position, rotation, scaled);
            Place(PropKind.GlebiaFloating, -1, position, rotation, Vector3.one * scale, scaled, footprint, false);
            return true;
        }
    }
}
