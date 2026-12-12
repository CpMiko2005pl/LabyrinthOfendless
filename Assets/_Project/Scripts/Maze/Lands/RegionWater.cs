using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Lands
{
    /// <summary>
    /// The standing water of a region of a land that has it (<see cref="LandProfile.FloodShare"/>):
    /// which corridors and chamber floors are flooded and how the ground sinks under them.
    /// Pure data in region metres, planned with the region on any thread; the ground mesh, the
    /// water surface, the vegetation and <see cref="Core.WorldWater"/> all read it from here.
    /// <para>
    /// Flooding is decided per node, in stretches picked by low-frequency noise. A floor tile
    /// is flooded when every node it touches is. The ground is a height per point of the 2 m
    /// lattice the ground mesh is built on: a point sinks to -<see cref="LandProfile.FloodDepth"/>
    /// when every tile that touches it is a flooded floor tile, so it never touches a wall, and
    /// stays at 0 otherwise. Between the points the ground slopes, which gives every pond and
    /// flooded corridor a muddy bank 2 m wide and walls that stand on dry ground. The water
    /// stands at <see cref="LandProfile.WaterSurface"/>, a few centimetres below the dry floor.
    /// </para>
    /// <para>
    /// Hideout rooms, their doorways and the node in front of each, the gates and the nodes at
    /// them, the start, loot nodes and cisterns (which have a basin of their own) stay dry.
    /// </para>
    /// </summary>
    public sealed class RegionWater
    {
        /// <summary>Spacing of the points the ground height is kept for, metres (the ground mesh lattice).</summary>
        public const float Lattice = 2f;

        private const int NoiseSalt = 0x4D415253;
        private const int IslandSalt = 0x49534C44;

        // An island needs water all round it this far, lattice steps, and keeps this far from
        // the next one.
        private const int IslandMoat = 2;
        private const int IslandSpacing = 5;

        private readonly RegionData _region;
        private readonly bool[] _floodedNodes;
        private readonly bool[] _eligible;
        private readonly float[] _ground;

        private RegionWater(RegionData region, LandProfile profile)
        {
            _region = region;
            Profile = profile;
            Columns = Mathf.RoundToInt(region.SizeX / Lattice) + 1;
            Rows = Mathf.RoundToInt(region.SizeZ / Lattice) + 1;
            _floodedNodes = new bool[region.NodesX * region.NodesY];
            _eligible = new bool[_floodedNodes.Length];
            _ground = new float[Columns * Rows];
        }

        /// <summary>The land's profile the water follows.</summary>
        public LandProfile Profile { get; }

        /// <summary>Height of the water surface relative to the dry floor, metres.</summary>
        public float Surface => Profile.WaterSurface;

        /// <summary>Lattice points along x and z.</summary>
        public int Columns { get; }

        public int Rows { get; }

        /// <summary>Nodes that are flooded.</summary>
        public int FloodedNodeCount { get; private set; }

        /// <summary>Nodes that could have flooded (floor nodes not kept dry by the rules).</summary>
        public int EligibleNodeCount { get; private set; }

        /// <summary>Lattice points sunk under the water.</summary>
        public int SunkPointCount { get; private set; }

        /// <summary>
        /// Plans the water of a region from the region alone; null when its land has no
        /// standing water. The same region always gets the same water.
        /// </summary>
        public static RegionWater Plan(RegionData region)
        {
            if (region == null)
            {
                throw new ArgumentNullException(nameof(region));
            }

            LandProfile profile = LandProfiles.Of(region.Land);
            if (!profile.HasStandingWater)
            {
                return null;
            }

            var water = new RegionWater(region, profile);
            water.MarkEligible();
            water.Flood();
            water.SinkLattice();
            water.RaiseIslands();
            return water;
        }

        // ---- Questions ----

        public bool IsFloodedNode(int x, int y)
        {
            return _region.ContainsNode(x, y) && _floodedNodes[y * _region.NodesX + x];
        }

        /// <summary>True for a floor tile under water: every node it touches is flooded.</summary>
        public bool IsFloodedTile(int tileX, int tileY)
        {
            if (!_region.IsFloorTile(tileX, tileY) || _region.IsBoundaryTile(tileX, tileY)
                || _region.IsHideoutRoomTile(tileX, tileY) || _region.IsHideoutDoorTile(tileX, tileY))
            {
                return false;
            }

            int x1 = tileX >> 1;
            int x0 = (tileX & 1) == 0 ? x1 - 1 : x1;
            int y1 = tileY >> 1;
            int y0 = (tileY & 1) == 0 ? y1 - 1 : y1;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    if (!IsFloodedNode(x, y))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>Ground height at a point of the 2 m lattice (whole metres, region space); 0 off the region.</summary>
        public float LatticeHeight(int xMetres, int zMetres)
        {
            int column = xMetres / (int)Lattice;
            int row = zMetres / (int)Lattice;
            if (xMetres < 0 || zMetres < 0 || column >= Columns || row >= Rows)
            {
                return 0f;
            }

            return _ground[row * Columns + column];
        }

        /// <summary>True when the lattice point at the given whole metres is sunk under the water.</summary>
        public bool IsSunk(int xMetres, int zMetres)
        {
            return LatticeHeight(xMetres, zMetres) < 0f;
        }

        /// <summary>
        /// True when any corner of the 2 m cell whose lower corner is at the given whole metres
        /// is sunk: the water surface covers part of it.
        /// </summary>
        public bool CellHasWater(int xMetres, int zMetres)
        {
            const int step = (int)Lattice;
            return IsSunk(xMetres, zMetres) || IsSunk(xMetres + step, zMetres)
                || IsSunk(xMetres, zMetres + step) || IsSunk(xMetres + step, zMetres + step);
        }

        /// <summary>
        /// True when the lattice point is dry but sunk points lie next to it: the muddy edge
        /// of the water.
        /// </summary>
        public bool IsBank(int xMetres, int zMetres)
        {
            if (IsSunk(xMetres, zMetres))
            {
                return false;
            }

            const int step = (int)Lattice;
            for (int dz = -step; dz <= step; dz += step)
            {
                for (int dx = -step; dx <= step; dx += step)
                {
                    if ((dx != 0 || dz != 0) && IsSunk(xMetres + dx, zMetres + dz))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Height of the ground at a point of the region, metres: 0 on dry floor, down to
        /// -<see cref="LandProfile.FloodDepth"/> under the water. Interpolated between the
        /// lattice points; the mesh triangulates the same points, so the two agree to a few
        /// centimetres on the banks and exactly elsewhere.
        /// </summary>
        public float GroundHeight(float x, float z)
        {
            float u = x / Lattice;
            float v = z / Lattice;
            int column = Mathf.FloorToInt(u);
            int row = Mathf.FloorToInt(v);
            if (column < 0 || row < 0 || column >= Columns - 1 || row >= Rows - 1)
            {
                return 0f;
            }

            float fx = u - column;
            float fz = v - row;
            int index = row * Columns + column;
            float bottom = Mathf.Lerp(_ground[index], _ground[index + 1], fx);
            float top = Mathf.Lerp(_ground[index + Columns], _ground[index + Columns + 1], fx);
            return Mathf.Lerp(bottom, top, fz);
        }

        /// <summary>Depth of the water at a point of the region, metres; 0 where there is none.</summary>
        public float WaterDepth(float x, float z)
        {
            return Mathf.Max(0f, Surface - GroundHeight(x, z));
        }

        /// <summary>Hash of the flooded nodes and the ground; equal water has equal checksums.</summary>
        public ulong ComputeChecksum()
        {
            ulong hash = 14695981039346656037UL;
            for (int i = 0; i < _floodedNodes.Length; i++)
            {
                hash = Mix(hash, _floodedNodes[i] ? 1u : 0u);
            }

            for (int i = 0; i < _ground.Length; i++)
            {
                hash = Mix(hash, (uint)Mathf.RoundToInt(_ground[i] * -1000f));
            }

            return hash;
        }

        // ---- Changes after planning ----

        /// <summary>
        /// Keeps the ground dry and level under a disc: every lattice cell the disc reaches
        /// gets its corners back to the dry floor, so a prop or a tree stands on a hummock with
        /// its own muddy bank. Called while the region is being planned, before anything else
        /// reads the water.
        /// </summary>
        public void KeepDry(float x, float z, float radius)
        {
            int c0 = Mathf.Max(0, Mathf.FloorToInt((x - radius) / Lattice));
            int c1 = Mathf.Min(Columns - 2, Mathf.FloorToInt((x + radius) / Lattice));
            int r0 = Mathf.Max(0, Mathf.FloorToInt((z - radius) / Lattice));
            int r1 = Mathf.Min(Rows - 2, Mathf.FloorToInt((z + radius) / Lattice));
            for (int row = r0; row <= r1 + 1; row++)
            {
                for (int column = c0; column <= c1 + 1; column++)
                {
                    int index = row * Columns + column;
                    if (_ground[index] < 0f)
                    {
                        _ground[index] = 0f;
                        SunkPointCount--;
                    }
                }
            }
        }

        // ---- Planning ----

        // Floor nodes that may flood: not a hideout, the node in front of a hideout door, a
        // gate node, the start, a loot node, or a node of a cistern or the start chamber.
        private void MarkEligible()
        {
            int nodesX = _region.NodesX;
            for (int y = 0; y < _region.NodesY; y++)
            {
                for (int x = 0; x < nodesX; x++)
                {
                    bool eligible = _region.IsFloorTile(MazeMetrics.NodeToTile(x), MazeMetrics.NodeToTile(y)) && !_region.IsHideout(x, y);
                    Chamber chamber = _region.GetChamber(x, y);
                    if (chamber != null && (chamber.Kind == ChamberKind.Cistern || chamber.Kind == ChamberKind.Start))
                    {
                        eligible = false;
                    }

                    _eligible[y * nodesX + x] = eligible;
                }
            }

            foreach (Vector2Int hideout in _region.Hideouts)
            {
                MazeDirection door = _region.GetHideoutDoor(hideout.x, hideout.y);
                KeepNodeDry(hideout.x + MazeDirections.Dx(door), hideout.y + MazeDirections.Dy(door));
            }

            for (int side = 0; side < MazeDirections.Count; side++)
            {
                Vector2Int gate = _region.GetGateNode((MazeDirection)side);
                KeepNodeDry(gate.x, gate.y);
            }

            KeepNodeDry(_region.StartNode.x, _region.StartNode.y);
            foreach (Vector2Int loot in _region.LootNodes)
            {
                KeepNodeDry(loot.x, loot.y);
            }
        }

        private void KeepNodeDry(int x, int y)
        {
            if (_region.ContainsNode(x, y))
            {
                _eligible[y * _region.NodesX + x] = false;
            }
        }

        // The wettest share of the eligible nodes floods, by a slow noise over the absolute
        // position, so the water comes in long stretches; a flooded node with no flooded
        // neighbour dries again, so there are no single wet tiles.
        private void Flood()
        {
            int nodesX = _region.NodesX;
            int seed = MazeHash.Combine(_region.WorldSeed, NoiseSalt);
            Vector2 origin = _region.AbsoluteOrigin;
            float scale = 1f / Mathf.Max(4f, Profile.FloodNoiseScale);
            var values = new List<float>(_floodedNodes.Length);
            var noise = new float[_floodedNodes.Length];
            for (int y = 0; y < _region.NodesY; y++)
            {
                for (int x = 0; x < nodesX; x++)
                {
                    int index = y * nodesX + x;
                    if (!_eligible[index])
                    {
                        continue;
                    }

                    float wx = origin.x + MazeMetrics.NodeCenter(x);
                    float wz = origin.y + MazeMetrics.NodeCenter(y);
                    noise[index] = MazeHash.Fractal2(seed, wx * scale, wz * scale, 3);
                    values.Add(noise[index]);
                }
            }

            EligibleNodeCount = values.Count;
            if (values.Count == 0)
            {
                return;
            }

            values.Sort();
            int keep = Mathf.Clamp(Mathf.RoundToInt(values.Count * Profile.FloodShare), 0, values.Count);
            float threshold = keep > 0 ? values[values.Count - keep] : float.MaxValue;
            for (int i = 0; i < noise.Length; i++)
            {
                _floodedNodes[i] = _eligible[i] && noise[i] >= threshold;
            }

            for (int y = 0; y < _region.NodesY; y++)
            {
                for (int x = 0; x < nodesX; x++)
                {
                    int index = y * nodesX + x;
                    if (_floodedNodes[index] && !HasFloodedNeighbour(x, y))
                    {
                        _floodedNodes[index] = false;
                    }
                }
            }

            int count = 0;
            for (int i = 0; i < _floodedNodes.Length; i++)
            {
                count += _floodedNodes[i] ? 1 : 0;
            }

            FloodedNodeCount = count;
        }

        private bool HasFloodedNeighbour(int x, int y)
        {
            for (int side = 0; side < MazeDirections.Count; side++)
            {
                var direction = (MazeDirection)side;
                int nx = x + MazeDirections.Dx(direction);
                int ny = y + MazeDirections.Dy(direction);
                if (!IsFloodedNode(nx, ny))
                {
                    continue;
                }

                // Joined through an open edge, or side by side in one chamber.
                int chamber = _region.GetChamberIndex(x, y);
                if (_region.IsOpen(x, y, direction) || (chamber >= 0 && chamber == _region.GetChamberIndex(nx, ny)))
                {
                    return true;
                }
            }

            return false;
        }

        private void SinkLattice()
        {
            int sunk = 0;
            float depth = -Mathf.Abs(Profile.FloodDepth);
            for (int row = 0; row < Rows; row++)
            {
                AxisTiles(row * (int)Lattice, out int az, out int bz);
                for (int column = 0; column < Columns; column++)
                {
                    AxisTiles(column * (int)Lattice, out int ax, out int bx);
                    if (AllFlooded(ax, bx, az, bz))
                    {
                        _ground[row * Columns + column] = depth;
                        sunk++;
                    }
                }
            }

            SunkPointCount = sunk;
        }

        // Large flooded chambers get a few small dry islands: a lattice point deep inside the
        // water of a chamber rises back to the floor, sometimes with a neighbour, and the
        // ground slopes up to it like any bank (reeds grow on it). Picked by a hash of the
        // absolute position, so the same chamber always has the same islands.
        private void RaiseIslands()
        {
            if (Profile.IslandChance <= 0f)
            {
                return;
            }

            int seed = MazeHash.Combine(_region.WorldSeed, IslandSalt);
            Vector2 origin = _region.AbsoluteOrigin;
            var islands = new List<Vector2Int>();
            for (int row = IslandMoat; row < Rows - IslandMoat; row++)
            {
                for (int column = IslandMoat; column < Columns - IslandMoat; column++)
                {
                    int x = column * (int)Lattice;
                    int z = row * (int)Lattice;
                    if (_region.GetChamberIndex(MazeMetrics.WorldToNode(x), MazeMetrics.WorldToNode(z)) < 0
                        || !SunkAround(column, row, IslandMoat) || NearIsland(islands, column, row))
                    {
                        continue;
                    }

                    uint hash = MazeHash.Hash(seed, Mathf.RoundToInt(origin.x) + x, Mathf.RoundToInt(origin.y) + z);
                    if ((hash & 0xFFFF) * (1f / 65536f) >= Profile.IslandChance)
                    {
                        continue;
                    }

                    islands.Add(new Vector2Int(column, row));
                    Raise(column, row);
                    // Half of them are two points long, along x or z.
                    if ((hash & 0x10000) != 0)
                    {
                        if ((hash & 0x20000) != 0)
                        {
                            Raise(column + 1, row);
                        }
                        else
                        {
                            Raise(column, row + 1);
                        }
                    }
                }
            }

            IslandCount = islands.Count;
        }

        /// <summary>Dry islands raised in large flooded chambers.</summary>
        public int IslandCount { get; private set; }

        private bool SunkAround(int column, int row, int reach)
        {
            for (int r = row - reach; r <= row + reach; r++)
            {
                for (int c = column - reach; c <= column + reach; c++)
                {
                    if (c < 0 || r < 0 || c >= Columns || r >= Rows || _ground[r * Columns + c] >= 0f)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool NearIsland(List<Vector2Int> islands, int column, int row)
        {
            for (int i = 0; i < islands.Count; i++)
            {
                if (Mathf.Abs(islands[i].x - column) < IslandSpacing && Mathf.Abs(islands[i].y - row) < IslandSpacing)
                {
                    return true;
                }
            }

            return false;
        }

        private void Raise(int column, int row)
        {
            int index = row * Columns + column;
            if (_ground[index] < 0f)
            {
                _ground[index] = 0f;
                SunkPointCount--;
            }
        }

        private bool AllFlooded(int ax, int bx, int az, int bz)
        {
            return IsFloodedTile(ax, az)
                && (bx == int.MinValue || IsFloodedTile(bx, az))
                && (bz == int.MinValue || IsFloodedTile(ax, bz))
                && (bx == int.MinValue || bz == int.MinValue || IsFloodedTile(bx, bz));
        }

        // Tiles whose closed range contains a whole-metre coordinate: two on a tile boundary,
        // one in the middle of a 4 m strip (the second is then int.MinValue). The same rule as
        // FragmentMeshBuilder.AxisTiles.
        private static void AxisTiles(int metres, out int a, out int b)
        {
            int pitch = (int)MazeMetrics.NodePitch;
            int thickness = (int)MazeMetrics.WallThickness;
            int node = Mathf.FloorToInt((float)metres / pitch);
            int rest = metres - node * pitch;
            if (rest == 0)
            {
                a = node * 2 - 1;
                b = node * 2;
            }
            else if (rest == thickness)
            {
                a = node * 2;
                b = node * 2 + 1;
            }
            else
            {
                a = rest < thickness ? node * 2 : node * 2 + 1;
                b = int.MinValue;
            }
        }

        private static ulong Mix(ulong hash, uint value)
        {
            unchecked
            {
                hash ^= value;
                hash *= 1099511628211UL;
                return hash;
            }
        }
    }
}
