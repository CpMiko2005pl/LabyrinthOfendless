using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// A generated region: pure, read-only data with no GameObjects behind it.
    /// <para>
    /// Nodes are the cells of the maze graph (6 m pitch). Tiles are the rasterised grid of
    /// (2N+1) x (2N+1) alternating wall and cell strips; see <see cref="MazeMetrics"/>.
    /// Positions are in region space: metres from the region's minimum corner; +Z points at
    /// the Beacon. <see cref="RegionToWorld"/> and <see cref="WorldToRegion"/> convert to and
    /// from the scene once a world has placed the region.
    /// </para>
    /// <para>
    /// The outermost tile strips are the boundary walls. The region shares each of them with
    /// a neighbour (<see cref="WorldLayout"/>): its last strip is the neighbour's first, so
    /// regions repeat every <see cref="PitchX"/> by <see cref="PitchZ"/> metres. Each boundary
    /// has one gateway, a floor tile in the wall, at the same place in both regions.
    /// </para>
    /// </summary>
    public sealed class RegionData
    {
        private const byte DeadEndFlag = 1;
        private const byte MainRouteFlag = 2;
        private const byte HideoutFlag = 4;

        private readonly byte[] _openMask;
        private readonly short[] _chamberIndex;
        private readonly int[] _pathSteps;
        private readonly byte[] _nodeFlags;
        private readonly bool[] _floor;
        private readonly float[] _wallHeight;
        private readonly float[] _skyOpenness;
        private readonly Vector2Int[] _gateNodes;
        private readonly Vector2Int[] _gateTiles;

        internal RegionData(RegionDraft draft)
        {
            Seed = draft.Seed;
            WorldSeed = draft.WorldSeed;
            Coordinates = draft.Coordinates;
            Version = draft.Version;
            Land = LandMap.Of(WorldSeed, Coordinates);
            Settings = draft.Settings;
            NodesX = draft.NodesX;
            NodesY = draft.NodesY;
            TilesX = draft.TilesX;
            TilesY = draft.TilesY;

            _openMask = draft.OpenMask;
            _chamberIndex = draft.ChamberIndex;
            _pathSteps = draft.PathSteps;
            _floor = draft.Floor;
            _wallHeight = draft.WallHeight;
            _skyOpenness = draft.SkyOpenness;

            _nodeFlags = new byte[draft.NodeCount];
            for (int i = 0; i < _nodeFlags.Length; i++)
            {
                byte flags = 0;
                if (draft.DeadEnd[i])
                {
                    flags |= DeadEndFlag;
                }

                if (draft.OnMainRoute[i])
                {
                    flags |= MainRouteFlag;
                }

                _nodeFlags[i] = flags;
            }

            foreach (Vector2Int node in draft.Hideouts)
            {
                _nodeFlags[node.y * NodesX + node.x] |= HideoutFlag;
            }

            Chambers = Array.AsReadOnly(draft.Chambers.ToArray());
            MainRoute = Array.AsReadOnly(draft.MainRoute.ToArray());
            DeadEnds = Array.AsReadOnly(draft.DeadEnds.ToArray());
            EnemySpawnNodes = Array.AsReadOnly(draft.EnemySpawnNodes.ToArray());
            LootNodes = Array.AsReadOnly(draft.LootNodes.ToArray());
            Hideouts = Array.AsReadOnly(draft.Hideouts.ToArray());

            StartNode = draft.StartNode;
            StartFacing = draft.StartFacing;
            GateNode = draft.GateNode;
            _gateNodes = (Vector2Int[])draft.Gates.Clone();
            _gateTiles = new Vector2Int[_gateNodes.Length];
            for (int side = 0; side < _gateNodes.Length; side++)
            {
                _gateTiles[side] = TileRasterizer.GateTile(_gateNodes[side], (MazeDirection)side);
            }

            GateTile = _gateTiles[(int)MazeDirection.North];
            DeadEndCountBeforeLoops = draft.DeadEndCountBeforeLoops;

            for (int i = 0; i < Chambers.Count; i++)
            {
                if (Chambers[i].Kind == ChamberKind.Start)
                {
                    StartChamber = Chambers[i];
                    break;
                }
            }

            Checksum = ComputeChecksum();
        }

        /// <summary>Seed of the region: the world seed hashed with <see cref="Coordinates"/> and <see cref="Version"/>.</summary>
        public int Seed { get; }

        /// <summary>
        /// How many times the labyrinth has rebuilt this region (the Shift); 0 for the region as
        /// it was first made. See <see cref="WorldLayout.RegionSeed(int, Vector2Int, int)"/>.
        /// </summary>
        public int Version { get; }

        /// <summary>Seed of the world the region belongs to.</summary>
        public int WorldSeed { get; }

        /// <summary>Which region of the world this is; see <see cref="WorldLayout"/>.</summary>
        public Vector2Int Coordinates { get; }

        /// <summary>The land the region belongs to (<see cref="LandMap"/>); it decides how the region is dressed.</summary>
        public LandKind Land { get; }

        /// <summary>
        /// The standing water of the region, or null when its land has none. Planned with the
        /// region (<see cref="RegionGenerator"/>); the world keeps the ground dry under the
        /// props and great trees before it builds anything.
        /// </summary>
        public Lands.RegionWater Water { get; internal set; }

        // Region-local sources of soot, fixed before any fragment worker starts.
        internal IReadOnlyList<Vector3> SootSources { get; set; }

        /// <summary>True for the region in which the player wakes; only it has a start chamber.</summary>
        public bool IsHome => Coordinates == WorldLayout.Home;

        /// <summary>The settings used, already sanitised. Treat as read-only.</summary>
        public RegionSettings Settings { get; }

        public int NodesX { get; }

        public int NodesY { get; }

        public int TilesX { get; }

        public int TilesY { get; }

        /// <summary>Extent along X in metres, including the closing wall strip.</summary>
        public float SizeX => MazeMetrics.TileMax(TilesX - 1);

        /// <summary>Extent along Z in metres, including the closing wall strip.</summary>
        public float SizeZ => MazeMetrics.TileMax(TilesY - 1);

        /// <summary>Distance along X between this region's corner and its east neighbour's, in metres.</summary>
        public float PitchX => NodesX * MazeMetrics.NodePitch;

        /// <summary>Distance along Z between this region's corner and its north neighbour's, in metres.</summary>
        public float PitchZ => NodesY * MazeMetrics.NodePitch;

        /// <summary>
        /// Where the region's minimum corner lies in the scene right now. Zero until a world
        /// places the region; the world moves it when the origin shifts. Main thread only.
        /// </summary>
        public Vector3 WorldOrigin { get; internal set; }

        /// <summary>
        /// The region's minimum corner in absolute metres from the home region's corner, as
        /// floats: for noise that must run on across region borders, not for placing things.
        /// </summary>
        public Vector2 AbsoluteOrigin => new Vector2(Coordinates.x * PitchX, Coordinates.y * PitchZ);

        public int FragmentsX => (NodesX + MazeMetrics.FragmentNodes - 1) / MazeMetrics.FragmentNodes;

        public int FragmentsY => (NodesY + MazeMetrics.FragmentNodes - 1) / MazeMetrics.FragmentNodes;

        /// <summary>Every chamber, the start chamber included.</summary>
        public IReadOnlyList<Chamber> Chambers { get; }

        /// <summary>
        /// Whether the tile belongs to the dry room.
        /// </summary>
        public bool IsUntouchedTile(int x, int y)
        {
            int index = GetChamberIndexAtTile(x, y);
            return index >= 0 && Chambers[index].Anomaly == AnomalyKind.Untouched;
        }

        /// <summary>
        /// The small chamber at the south edge in which the player wakes. Only the home region
        /// has one; null everywhere else.
        /// </summary>
        public Chamber StartChamber { get; }

        /// <summary>
        /// Where the region is entered: in the home region the node on which the player wakes,
        /// in every other the node at the south gate.
        /// </summary>
        public Vector2Int StartNode { get; }

        /// <summary>Direction one faces at the start node: toward the way on.</summary>
        public MazeDirection StartFacing { get; }

        /// <summary>The node at the north gate, through which the way toward the Beacon leaves the region.</summary>
        public Vector2Int GateNode { get; }

        /// <summary>The boundary tile the north gate opens: a floor tile in the north wall.</summary>
        public Vector2Int GateTile { get; }

        /// <summary>The node that stands at the gate in the given wall: the last one before the boundary.</summary>
        public Vector2Int GetGateNode(MazeDirection side)
        {
            return _gateNodes[(int)side];
        }

        /// <summary>The boundary tile the gate in the given wall opens.</summary>
        public Vector2Int GetGateTile(MazeDirection side)
        {
            return _gateTiles[(int)side];
        }

        /// <summary>True for the four floor tiles that are gateways through the boundary walls.</summary>
        public bool IsGateTile(int tileX, int tileY)
        {
            for (int side = 0; side < _gateTiles.Length; side++)
            {
                if (_gateTiles[side].x == tileX && _gateTiles[side].y == tileY)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True for the outermost tile strips: the walls shared with the neighbouring regions.</summary>
        public bool IsBoundaryTile(int tileX, int tileY)
        {
            return ContainsTile(tileX, tileY) && (tileX == 0 || tileY == 0 || tileX == TilesX - 1 || tileY == TilesY - 1);
        }

        /// <summary>A region-space position in the scene, where the world has placed the region.</summary>
        public Vector3 RegionToWorld(Vector3 regionPosition)
        {
            return regionPosition + WorldOrigin;
        }

        /// <summary>A scene position in region space.</summary>
        public Vector3 WorldToRegion(Vector3 worldPosition)
        {
            return worldPosition - WorldOrigin;
        }

        /// <summary>Shortest way from the start node to the gate node, both included.</summary>
        public IReadOnlyList<Vector2Int> MainRoute { get; }

        /// <summary>Corridor nodes with a single way out, after loops were made.</summary>
        public IReadOnlyList<Vector2Int> DeadEnds { get; }

        /// <summary>Number of dead ends the maze had before some were turned into loops.</summary>
        public int DeadEndCountBeforeLoops { get; }

        /// <summary>
        /// Nodes where enemies may appear, ordered by walking distance from the start,
        /// nearest first. None is closer than <see cref="RegionSettings.MinEnemyPathDistance"/>.
        /// </summary>
        public IReadOnlyList<Vector2Int> EnemySpawnNodes { get; }

        /// <summary>Dead ends that hold loot. Data only for now.</summary>
        public IReadOnlyList<Vector2Int> LootNodes { get; }

        /// <summary>
        /// Dead ends built as hideouts: a roofed room whose only way out, the edge toward its
        /// one open neighbour, is walled up to a doorway (<see cref="GetHideoutDoor"/>).
        /// </summary>
        public IReadOnlyList<Vector2Int> Hideouts { get; }

        public bool IsHideout(int x, int y)
        {
            return ContainsNode(x, y) && (_nodeFlags[y * NodesX + x] & HideoutFlag) != 0;
        }

        /// <summary>The side of a hideout node its doorway is on: its only open edge.</summary>
        public MazeDirection GetHideoutDoor(int x, int y)
        {
            for (int side = 0; side < MazeDirections.Count; side++)
            {
                if (IsOpen(x, y, (MazeDirection)side))
                {
                    return (MazeDirection)side;
                }
            }

            return MazeDirection.North;
        }

        /// <summary>True for the floor tile of a hideout room (not its doorway).</summary>
        public bool IsHideoutRoomTile(int tileX, int tileY)
        {
            return (tileX & 1) == 1 && (tileY & 1) == 1 && IsHideout(tileX >> 1, tileY >> 1);
        }

        /// <summary>True for the edge tile between a hideout and its neighbour, where the doorway is.</summary>
        public bool IsHideoutDoorTile(int tileX, int tileY)
        {
            return HideoutOfDoorTile(tileX, tileY, out _);
        }

        /// <summary>The hideout node whose doorway is in an edge tile, if any.</summary>
        public bool HideoutOfDoorTile(int tileX, int tileY, out Vector2Int hideout)
        {
            hideout = default;
            bool oddX = (tileX & 1) == 1;
            bool oddY = (tileY & 1) == 1;
            if (oddX == oddY)
            {
                return false;
            }

            // An edge tile lies between two nodes, along x (odd x, even y) or along y.
            int ax = oddX ? tileX >> 1 : (tileX >> 1) - 1;
            int ay = oddX ? (tileY >> 1) - 1 : tileY >> 1;
            int bx = tileX >> 1;
            int by = tileY >> 1;
            if (IsHideout(ax, ay) && IsOpen(ax, ay, oddX ? MazeDirection.North : MazeDirection.East))
            {
                hideout = new Vector2Int(ax, ay);
                return true;
            }

            if (IsHideout(bx, by) && IsOpen(bx, by, oddX ? MazeDirection.South : MazeDirection.West))
            {
                hideout = new Vector2Int(bx, by);
                return true;
            }

            return false;
        }

        /// <summary>Hash of the whole content; equal regions have equal checksums.</summary>
        public ulong Checksum { get; }

        // ---- Nodes ----

        public bool ContainsNode(int x, int y)
        {
            return x >= 0 && y >= 0 && x < NodesX && y < NodesY;
        }

        /// <summary>True when one can walk from the node in the given direction.</summary>
        public bool IsOpen(int x, int y, MazeDirection direction)
        {
            return ContainsNode(x, y) && (_openMask[y * NodesX + x] & (1 << (int)direction)) != 0;
        }

        public bool IsOpen(Vector2Int node, MazeDirection direction)
        {
            return IsOpen(node.x, node.y, direction);
        }

        /// <summary>Number of ways out of a node.</summary>
        public int GetOpenCount(int x, int y)
        {
            if (!ContainsNode(x, y))
            {
                return 0;
            }

            int mask = _openMask[y * NodesX + x];
            return (mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1) + ((mask >> 3) & 1);
        }

        /// <summary>Index into <see cref="Chambers"/>, or -1 for a corridor node.</summary>
        public int GetChamberIndex(int x, int y)
        {
            return ContainsNode(x, y) ? _chamberIndex[y * NodesX + x] : -1;
        }

        /// <summary>The chamber a node belongs to, or null for a corridor node.</summary>
        public Chamber GetChamber(int x, int y)
        {
            int index = GetChamberIndex(x, y);
            return index >= 0 ? Chambers[index] : null;
        }

        /// <summary>Walking distance from the start in nodes, or -1 outside the region.</summary>
        public int GetPathSteps(int x, int y)
        {
            return ContainsNode(x, y) ? _pathSteps[y * NodesX + x] : -1;
        }

        /// <summary>Walking distance from the start in metres, or -1 outside the region.</summary>
        public float GetPathDistance(int x, int y)
        {
            int steps = GetPathSteps(x, y);
            return steps < 0 ? -1f : steps * MazeMetrics.NodePitch;
        }

        public float GetPathDistance(Vector2Int node)
        {
            return GetPathDistance(node.x, node.y);
        }

        public bool IsDeadEnd(int x, int y)
        {
            return ContainsNode(x, y) && (_nodeFlags[y * NodesX + x] & DeadEndFlag) != 0;
        }

        public bool IsOnMainRoute(int x, int y)
        {
            return ContainsNode(x, y) && (_nodeFlags[y * NodesX + x] & MainRouteFlag) != 0;
        }

        /// <summary>Centre of a node on the ground, in region space.</summary>
        public Vector3 GetNodeCenter(int x, int y)
        {
            return new Vector3(MazeMetrics.NodeCenter(x), 0f, MazeMetrics.NodeCenter(y));
        }

        public Vector3 GetNodeCenter(Vector2Int node)
        {
            return GetNodeCenter(node.x, node.y);
        }

        /// <summary>Node whose 6 m band contains a scene position. May lie outside the region.</summary>
        public Vector2Int WorldToNode(Vector3 position)
        {
            position -= WorldOrigin;
            return new Vector2Int(MazeMetrics.WorldToNode(position.x), MazeMetrics.WorldToNode(position.z));
        }

        // ---- Tiles ----

        public bool ContainsTile(int tileX, int tileY)
        {
            return tileX >= 0 && tileY >= 0 && tileX < TilesX && tileY < TilesY;
        }

        /// <summary>True for walkable tiles. Everything outside the region is not floor.</summary>
        public bool IsFloorTile(int tileX, int tileY)
        {
            return ContainsTile(tileX, tileY) && _floor[tileY * TilesX + tileX];
        }

        /// <summary>True for tiles that hold a wall. Everything outside the region is not wall.</summary>
        public bool IsWallTile(int tileX, int tileY)
        {
            return ContainsTile(tileX, tileY) && !_floor[tileY * TilesX + tileX];
        }

        /// <summary>Height of the wall on a tile in metres; zero for floor and outside the region.</summary>
        public float GetWallHeight(int tileX, int tileY)
        {
            return ContainsTile(tileX, tileY) ? _wallHeight[tileY * TilesX + tileX] : 0f;
        }

        /// <summary>
        /// How much sky a floor tile sees, 0..1: low in a corridor between tall walls, high in
        /// a chamber. Wall tiles and everything outside the region report 1.
        /// </summary>
        public float GetSkyOpenness(int tileX, int tileY)
        {
            return ContainsTile(tileX, tileY) ? _skyOpenness[tileY * TilesX + tileX] : 1f;
        }

        /// <summary>
        /// Chamber a tile lies in, or -1. Doorways and corridor tiles report -1; the slabs and
        /// pillars inside a chamber report the chamber.
        /// </summary>
        public int GetChamberIndexAtTile(int tileX, int tileY)
        {
            if (!ContainsTile(tileX, tileY))
            {
                return -1;
            }

            int x1 = tileX >> 1;
            int x0 = (tileX & 1) == 0 ? x1 - 1 : x1;
            int y1 = tileY >> 1;
            int y0 = (tileY & 1) == 0 ? y1 - 1 : y1;

            int chamber = GetChamberIndex(x0, y0);
            if (chamber < 0)
            {
                return -1;
            }

            if (GetChamberIndex(x1, y0) != chamber || GetChamberIndex(x0, y1) != chamber || GetChamberIndex(x1, y1) != chamber)
            {
                return -1;
            }

            return chamber;
        }

        /// <summary>Centre of a tile on the ground, in region space.</summary>
        public Vector3 GetTileCenter(int tileX, int tileY)
        {
            return new Vector3(MazeMetrics.TileCenter(tileX), 0f, MazeMetrics.TileCenter(tileY));
        }

        /// <summary>Tile that contains a scene position. May lie outside the region.</summary>
        public Vector2Int WorldToTile(Vector3 position)
        {
            position -= WorldOrigin;
            return new Vector2Int(MazeMetrics.WorldToTile(position.x), MazeMetrics.WorldToTile(position.z));
        }

        // ---- Fragments ----

        /// <summary>Nodes covered by a fragment.</summary>
        public RectInt GetFragmentNodeRange(int fragmentX, int fragmentY)
        {
            int x = fragmentX * MazeMetrics.FragmentNodes;
            int y = fragmentY * MazeMetrics.FragmentNodes;
            int width = Mathf.Min(MazeMetrics.FragmentNodes, NodesX - x);
            int height = Mathf.Min(MazeMetrics.FragmentNodes, NodesY - y);
            return new RectInt(x, y, width, height);
        }

        /// <summary>
        /// Tiles a fragment covers. The last fragment along an axis also covers the closing
        /// wall strip, so the ranges of all fragments cover the tile grid exactly once. That
        /// strip is the first strip of the neighbouring region, which builds the wall itself;
        /// this region only gives it the faces that look into its own corridors and plants them.
        /// </summary>
        public RectInt GetFragmentTileRange(int fragmentX, int fragmentY)
        {
            RectInt nodes = GetFragmentNodeRange(fragmentX, fragmentY);
            int width = nodes.width * 2 + (fragmentX == FragmentsX - 1 ? 1 : 0);
            int height = nodes.height * 2 + (fragmentY == FragmentsY - 1 ? 1 : 0);
            return new RectInt(nodes.x * 2, nodes.y * 2, width, height);
        }

        /// <summary>Minimum corner of a fragment in region space; its meshes are built relative to this point.</summary>
        public Vector3 GetFragmentOrigin(int fragmentX, int fragmentY)
        {
            return new Vector3(fragmentX * MazeMetrics.FragmentSize, 0f, fragmentY * MazeMetrics.FragmentSize);
        }

        /// <summary>Seed for anything random that belongs to one fragment.</summary>
        public int GetFragmentSeed(int fragmentX, int fragmentY)
        {
            return unchecked((int)MazeHash.Hash(Seed, fragmentX, fragmentY, 0x46524147));
        }

        // ---- Comparison ----

        /// <summary>True when the other region has exactly the same content.</summary>
        public bool ContentEquals(RegionData other)
        {
            if (other == null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (WorldSeed != other.WorldSeed || Coordinates != other.Coordinates || Version != other.Version || Seed != other.Seed || NodesX != other.NodesX || NodesY != other.NodesY || Checksum != other.Checksum)
            {
                return false;
            }

            if (StartNode != other.StartNode || StartFacing != other.StartFacing || GateNode != other.GateNode
                || DeadEndCountBeforeLoops != other.DeadEndCountBeforeLoops || Chambers.Count != other.Chambers.Count)
            {
                return false;
            }

            for (int i = 0; i < Chambers.Count; i++)
            {
                Chamber a = Chambers[i];
                Chamber b = other.Chambers[i];
                if (a.Kind != b.Kind || a.Anomaly != b.Anomaly || !a.Nodes.Equals(b.Nodes) || a.Doors.Count != b.Doors.Count)
                {
                    return false;
                }

                for (int d = 0; d < a.Doors.Count; d++)
                {
                    if (!a.Doors[d].Equals(b.Doors[d]))
                    {
                        return false;
                    }
                }
            }

            for (int side = 0; side < _gateNodes.Length; side++)
            {
                if (_gateNodes[side] != other._gateNodes[side])
                {
                    return false;
                }
            }

            return ArraysEqual(_openMask, other._openMask)
                && ArraysEqual(_chamberIndex, other._chamberIndex)
                && ArraysEqual(_pathSteps, other._pathSteps)
                && ArraysEqual(_nodeFlags, other._nodeFlags)
                && ArraysEqual(_floor, other._floor)
                && ArraysEqual(_wallHeight, other._wallHeight)
                && ArraysEqual(_skyOpenness, other._skyOpenness)
                && ListsEqual(MainRoute, other.MainRoute)
                && ListsEqual(DeadEnds, other.DeadEnds)
                && ListsEqual(EnemySpawnNodes, other.EnemySpawnNodes)
                && ListsEqual(LootNodes, other.LootNodes)
                && ListsEqual(Hideouts, other.Hideouts);
        }

        private static bool ArraysEqual<T>(T[] a, T[] b) where T : struct, IEquatable<T>
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (!a[i].Equals(b[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool ListsEqual(IReadOnlyList<Vector2Int> a, IReadOnlyList<Vector2Int> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        private ulong ComputeChecksum()
        {
            ulong hash = 14695981039346656037UL;
            hash = Mix(hash, (uint)NodesX);
            hash = Mix(hash, (uint)NodesY);

            for (int i = 0; i < _openMask.Length; i++)
            {
                uint node = _openMask[i] | ((uint)_nodeFlags[i] << 4) | ((uint)(ushort)_chamberIndex[i] << 8);
                hash = Mix(hash, node);
                hash = Mix(hash, (uint)_pathSteps[i]);
            }

            for (int i = 0; i < _floor.Length; i++)
            {
                uint height = (uint)Mathf.RoundToInt(_wallHeight[i] * 16f);
                uint openness = (uint)Mathf.RoundToInt(_skyOpenness[i] * 65535f);
                hash = Mix(hash, (_floor[i] ? 1u : 0u) | (height << 1) | (openness << 12));
            }

            hash = MixList(hash, MainRoute);
            hash = MixList(hash, DeadEnds);
            hash = MixList(hash, EnemySpawnNodes);
            hash = MixList(hash, LootNodes);
            hash = MixList(hash, Hideouts);

            for (int i = 0; i < Chambers.Count; i++)
            {
                Chamber chamber = Chambers[i];
                hash = Mix(hash, (uint)chamber.Kind | ((uint)chamber.X << 4) | ((uint)chamber.Y << 12)
                    | ((uint)chamber.Width << 20) | ((uint)chamber.Height << 26));
                if (chamber.Anomaly != AnomalyKind.None) hash = Mix(hash, (uint)chamber.Anomaly);
                hash = Mix(hash, (uint)chamber.Doors.Count);
            }

            hash = Mix(hash, (uint)StartNode.x | ((uint)StartNode.y << 10) | ((uint)StartFacing << 20));
            for (int side = 0; side < _gateNodes.Length; side++)
            {
                hash = Mix(hash, (uint)_gateNodes[side].x | ((uint)_gateNodes[side].y << 10));
            }

            hash = Mix(hash, unchecked((uint)Coordinates.x));
            hash = Mix(hash, unchecked((uint)Coordinates.y));
            return hash;
        }

        private static ulong MixList(ulong hash, IReadOnlyList<Vector2Int> nodes)
        {
            hash = Mix(hash, (uint)nodes.Count);
            for (int i = 0; i < nodes.Count; i++)
            {
                hash = Mix(hash, (uint)nodes[i].x | ((uint)nodes[i].y << 16));
            }

            return hash;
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
