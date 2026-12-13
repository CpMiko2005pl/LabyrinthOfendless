using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Lands;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Building
{
    /// <summary>
    /// Turns the tiles of one fragment into two meshes: the walls and the ground.
    /// <para>
    /// The boundary walls of a region are shared with its neighbours. A region builds the
    /// strips on its south and west sides (its first tile row and column) with their tops,
    /// their gateways and their buttresses on both faces; of the strips on its north and east
    /// sides, which the neighbours build, it only adds the faces that look into its own
    /// corridors. Together the fragments of adjoining regions make closed walls.
    /// </para>
    /// <para>
    /// Vertices are relative to the fragment origin (<see cref="RegionData.GetFragmentOrigin"/>).
    /// uv0 is in world metres: (x, z) on the ground and on wall tops, (distance along the wall,
    /// height) on wall sides. Tangents follow uv0.
    /// </para>
    /// <para>
    /// Vertex colour: r = ambient / sky openness (ground: the openness of the tiles around the
    /// vertex; wall sides: that value at the base rising to 1 at the top; tops: 1),
    /// g = on the ground the chamber weight (<see cref="SampleChamber"/>: 0 in a corridor,
    /// 1 in a chamber), on walls a random tint per tile (not read by the shaders),
    /// b = low-frequency world-space noise meant as a moss or wetness mask.
    /// </para>
    /// <para>
    /// Vertex alpha is read by the world shaders (Shaders/Include). On wall sides it is the
    /// distance below the top of that wall in metres divided by <see cref="TopDepthRange"/>,
    /// and 0 on wall tops. On the ground it is the clearance from the walls: 0 where a vertex
    /// touches a wall and 1 elsewhere, which between the vertices of the 2 m lattice comes out
    /// as the distance to the nearest wall divided by two metres.
    /// </para>
    /// <para>
    /// The ground is flat at height zero except in the basin of a cistern
    /// (<see cref="WaterPool"/>), where it steps down from a coping to the bottom; those faces
    /// are part of the ground mesh, so the collider and the NavMesh follow them. In a land
    /// with standing water (<see cref="RegionWater"/>) the points of the 2 m lattice under a
    /// flooded stretch sink too, the ground sloping down to them from the dry points around,
    /// and a third mesh holds the water surface over them.
    /// </para>
    /// <para>
    /// The ground also carries uv1, because its four colour channels are taken: x is the soil
    /// weight (<see cref="VegetationField.SoilWeight"/>: the paving has gone under earth where
    /// the grass grows), y the wear (1 on the threshold stone of a gateway).
    /// </para>
    /// </summary>
    public sealed class FragmentMeshBuilder
    {
        /// <summary>No quad is larger than this along either side, in metres.</summary>
        public const float MaxQuadSize = 2f;

        /// <summary>
        /// Metres below the wall top that a vertex alpha of 1 stands for. The shaders know it
        /// as LABYRINTH_TOP_DEPTH_RANGE (LabyrinthCommon.hlsl).
        /// </summary>
        public const float TopDepthRange = 16f;

        private const int TintSalt = 0x54494E54;
        private const int MossSalt = 0x4D4F5353;
        private const float MossNoiseScale = 1f / 11f;
        private const float StepFaceOpenness = 0.8f;
        private const float LevelEpsilon = 0.01f;
        private const int MaxLines = 4;
        private const int MaxLevels = 64;

        // Boundary walls: a base course along the whole wall, a buttress on every second
        // pillar and a gatehouse around each gateway. Depths are how far a piece stands proud
        // of the wall face, metres.
        private const float PlinthDepth = 0.3f;
        private const float PlinthHeight = 1.4f;
        private const float ButtressDepth = 0.55f;
        private const float ButtressHeight = 13f;
        private const int ButtressEveryTiles = 4;
        private const float GatePierWidth = 1f;
        private const float GatePierDepth = 0.6f;
        private const float OutsideBaseOpenness = 0.25f;

        // The arch of a gatehouse (see AddGateway): how far its frame rises above the crown,
        // the ring of voussoirs, the keystone and the imposts it springs from, metres.
        private const float GateFrameHeight = 1.8f;
        private const int ArchSegments = 12;
        private const int MaxArchAngles = ArchSegments + 3;
        private const float ArchAngleSnap = 0.02f;
        private const float ArchRingWidth = 0.5f;
        private const float ArchRingDepth = 0.12f;
        private const float KeystoneWidth = 0.7f;
        private const float KeystoneDepth = 0.24f;
        private const float KeystoneDrop = 0.15f;
        private const float KeystoneRise = 0.2f;
        private const float ImpostHeight = 0.35f;
        private const float ImpostDepth = 0.2f;
        // Hideouts (see AddHideoutDoorway), metres.
        public const float HideoutDoorWidth = 1.3f;
        public const float HideoutDoorHeight = 2.4f;
        public const float HideoutRoofHeight = 3.1f;

        // How far the infill of a doorway is set back from each face of the wall, so the
        // passage through it is this much shorter than the wall is thick.
        public const float HideoutDoorRecess = 0.04f;
        public const float HideoutDoorDepth = MazeMetrics.WallThickness - 2f * HideoutDoorRecess;
        private const float HideoutRoofThickness = 0.35f;
        private const float HideoutRoofOverlap = 0.15f;
        private const float HideoutInfillOverlap = 0.1f;
        private const float HideoutInfillStep = 0.5f;

        private const int ArchFlat = 0;
        private const int ArchIntrados = 1;
        private const int ArchExtrados = 2;

        private const int FaceEast = 1;
        private const int FaceWest = 2;
        private const int FaceNorth = 4;
        private const int FaceSouth = 8;
        private const int FaceTop = 16;
        private const int FaceBottom = 32;

        private static readonly Vector4 s_tangentX = new Vector4(1f, 0f, 0f, -1f);

        private readonly RegionData _region;
        private readonly MeshBuffer _ownBuffer = new MeshBuffer();
        private readonly Vector2 _noiseOffset;
        private MeshBuffer _buffer;
        private readonly float[][] _lineLevels = new float[MaxLines][];
        private readonly int[] _lineCounts = new int[MaxLines];
        private readonly int[] _lineStarts = new int[MaxLines];
        private readonly int _tintSeed;
        private readonly int _mossSeed;

        // The soil weight of every lattice point of the fragment being filled, so that the
        // tiles that share a point work it out once. Negative: not asked yet.
        private const int SoilCacheSide = 28;
        private readonly VegetationField _field;
        private readonly RegionWater _water;
        private readonly float _litterDrift;
        private readonly float[] _soilCache = new float[SoilCacheSide * SoilCacheSide];
        private int _soilCacheX;
        private int _soilCacheZ;

        // The basin cell being built: its lower corner, the openness at its four corners, the
        // local frame of its steps and the points of the piece being added.
        private readonly Vector3[] _basinPoints = new Vector3[6];
        private readonly float[] _basinOpenness = new float[4];
        private float _basinX;
        private float _basinZ;
        private Vector3 _basinCorner;
        private Vector3 _basinU;
        private Vector3 _basinV;
        private Vector3 _basinOrigin;

        // The arch being built: the angles of its joints from the springing on the a0 side (pi)
        // to the one on the a1 side (0), two rows of vertices along them with their positions,
        // and the frame of the gateway (see AddGateway).
        private readonly float[] _archAngles = new float[MaxArchAngles];
        private readonly int[] _archRowA = new int[MaxArchAngles];
        private readonly int[] _archRowB = new int[MaxArchAngles];
        private readonly Vector3[] _archPointA = new Vector3[MaxArchAngles];
        private readonly Vector3[] _archPointB = new Vector3[MaxArchAngles];
        private int _archCount;
        private float _archCentre;
        private float _archSpring;
        private float _archRadius;
        private bool _gateAlongX;
        private float _gateTop;
        private byte _gateTint;
        private Vector3 _gateOrigin;

        // The doorway of a hideout being built (see AddHideoutDoorway).
        private readonly float[] _doorLevels = new float[16];
        private bool _doorAlongX;
        private float _doorTop;
        private byte _doorTint;
        private Vector3 _doorOrigin;

        private readonly WallCrownBuilder _crowns;

        public FragmentMeshBuilder(RegionData region, RegionDressing dressing = null)
        {
            _region = region ?? throw new System.ArgumentNullException(nameof(region));
            _crowns = new WallCrownBuilder(region, dressing?.Props);
            _field = new VegetationField(region, VegetationSettings.Default);
            _water = region.Water;
            _litterDrift = Lands.LandProfiles.Of(region.Land).LitterDrift;
            _tintSeed = MazeHash.Combine(region.Seed, TintSalt);
            _mossSeed = MossSeed(region.WorldSeed);
            _noiseOffset = region.AbsoluteOrigin;
            _buffer = _ownBuffer;
            for (int i = 0; i < MaxLines; i++)
            {
                _lineLevels[i] = new float[MaxLevels];
            }
        }

        /// <summary>
        /// Builds the region as if it stood alone: the boundary walls get their outward faces
        /// and the north and east walls are built in full. Off by default, because in the
        /// world the neighbouring regions supply those parts. For previews and tests.
        /// </summary>
        public bool BuildOuterBoundaryFaces { get; set; }

        /// <summary>
        /// Whether the boundary walls this region builds get their base course, buttresses and
        /// gatehouses. On by default; without it a gateway is a bare hole in the wall.
        /// </summary>
        public bool BuildBoundaryDressing { get; set; } = true;

        /// <summary>Builds the wall mesh of a fragment, or returns null when it has no walls.</summary>
        public Mesh BuildWalls(int fragmentX, int fragmentY)
        {
            _ownBuffer.Clear();
            FillWalls(fragmentX, fragmentY, _ownBuffer);
            return _ownBuffer.ToMesh($"Walls {fragmentX},{fragmentY}");
        }

        /// <summary>Builds the ground mesh of a fragment, or returns null when it has no floor.</summary>
        public Mesh BuildGround(int fragmentX, int fragmentY)
        {
            _ownBuffer.Clear();
            FillGround(fragmentX, fragmentY, _ownBuffer);
            return _ownBuffer.ToMesh($"Ground {fragmentX},{fragmentY}");
        }

        /// <summary>
        /// Fills the vertex lists of both meshes of a fragment. Touches no Unity object, so it
        /// may run on a worker thread; a builder serves one thread at a time.
        /// </summary>
        public void Fill(int fragmentX, int fragmentY, FragmentMeshData data)
        {
            data.Walls.Clear();
            data.Ground.Clear();
            data.Water.Clear();
            FillWalls(fragmentX, fragmentY, data.Walls);
            _crowns.Fill(fragmentX, fragmentY, data.Crowns);
            FillGround(fragmentX, fragmentY, data.Ground);
            FillWater(fragmentX, fragmentY, data.Water);
        }

        /// <summary>Builds the water surface mesh of a fragment, or returns null when it has no standing water.</summary>
        public Mesh BuildWater(int fragmentX, int fragmentY)
        {
            _ownBuffer.Clear();
            FillWater(fragmentX, fragmentY, _ownBuffer);
            return _ownBuffer.ToMesh($"Water {fragmentX},{fragmentY}");
        }

        // One flat quad at the water level over every 2 m cell of the fragment that has a
        // sunk corner. Where the ground stands above the water, the ground hides it; the water
        // shader fades its edge where it meets the slope of the bank. Vertex colour (as
        // Labyrinth/Water expects): r = sky openness of the ground below, g = nearness of a
        // wall, b = how much floating debris gathers there (see WaterColor), a = 1. The tangent
        // lies along the corridor (zero in junctions and chambers), see WaterAxis.
        private void FillWater(int fragmentX, int fragmentY, MeshBuffer buffer)
        {
            if (_water == null)
            {
                return;
            }

            RectInt tiles = _region.GetFragmentTileRange(fragmentX, fragmentY);
            Vector3 origin = _region.GetFragmentOrigin(fragmentX, fragmentY);
            int step = (int)MaxQuadSize;
            int x0 = Mathf.RoundToInt(MazeMetrics.TileMin(tiles.xMin));
            int z0 = Mathf.RoundToInt(MazeMetrics.TileMin(tiles.yMin));
            int x1 = Mathf.RoundToInt(MazeMetrics.TileMax(tiles.xMax - 1));
            int z1 = Mathf.RoundToInt(MazeMetrics.TileMax(tiles.yMax - 1));
            float y = _water.Surface;
            for (int z = z0; z < z1; z += step)
            {
                for (int x = x0; x < x1; x += step)
                {
                    if (!_water.CellHasWater(x, z))
                    {
                        continue;
                    }

                    int first = buffer.VertexCount;
                    for (int i = 0; i < 4; i++)
                    {
                        int vx = x + (i & 1) * step;
                        int vz = z + (i >> 1) * step;
                        buffer.AddVertex(new Vector3(vx - origin.x, y, vz - origin.z), Vector3.up, WaterAxis(vx, vz), new Vector2(vx, vz), WaterColor(vx, vz));
                    }

                    buffer.AddGridQuads(first, 1, 1);
                }
            }
        }

        /// <summary>Distance from a wall over which the water stops mirroring it, metres.</summary>
        public const float WaterWallReach = 2.5f;

        // The colour of a vertex of the water surface at a lattice point: the openness of the
        // sky, the nearness of a wall (1 at its foot, 0 from WaterWallReach on) and where the
        // water gathers floating duckweed and leaves: along the walls, in dead ends and among
        // the reeds (the same patch noise that places the reed clumps), a little everywhere.
        private Color32 WaterColor(int x, int z)
        {
            float nearWall;
            if (Clearance(x, z) == 0)
            {
                nearWall = 1f;
            }
            else
            {
                float wallDistance = _field.WallDistance(x, z, out _);
                nearWall = wallDistance < float.MaxValue ? 1f - Mathf.Clamp01(wallDistance / WaterWallReach) : 0f;
            }

            float gather = 0.12f + 0.78f * nearWall * nearWall;
            if (IsDeadEnd(x, z))
            {
                gather = Mathf.Max(gather, 0.95f);
            }

            if (_water.Profile.ReedRate > 0f)
            {
                float reeds = VegetationField.Smooth01((_field.GrassPatch(x + 311f, z - 173f, 5f) - 0.35f) / 0.3f);
                float shallow = _water.IsSunk(x, z) && !NextToDryPoint(x, z) ? 0.45f : 1f;
                gather = Mathf.Max(gather, reeds * shallow * 0.85f);
            }

            return new Color32(ToByte(SampleOpenness(x, z)), ToByte(nearWall), ToByte(gather), 255);
        }

        // The way a corridor runs at a lattice point: (1, 0, 0) along x, (0, 0, 1) along z, zero
        // in a junction, a bend or a chamber. The water mirrors the walls only across it.
        private Vector4 WaterAxis(int x, int z)
        {
            int nx = MazeMetrics.WorldToNode(x);
            int ny = MazeMetrics.WorldToNode(z);
            if (!_region.ContainsNode(nx, ny) || _region.GetChamberIndex(nx, ny) >= 0)
            {
                return new Vector4(0f, 0f, 0f, -1f);
            }

            bool alongX = false, alongZ = false;
            for (int side = 0; side < MazeDirections.Count; side++)
            {
                var direction = (MazeDirection)side;
                if (_region.IsOpen(nx, ny, direction))
                {
                    alongX |= MazeDirections.Dx(direction) != 0;
                    alongZ |= MazeDirections.Dy(direction) != 0;
                }
            }

            if (alongX == alongZ)
            {
                return new Vector4(0f, 0f, 0f, -1f);
            }

            return alongX ? new Vector4(1f, 0f, 0f, -1f) : new Vector4(0f, 0f, 1f, -1f);
        }

        // A corridor node with a single way out (not part of a chamber).
        private bool IsDeadEnd(float x, float z)
        {
            int nx = MazeMetrics.WorldToNode(x);
            int ny = MazeMetrics.WorldToNode(z);
            if (!_region.ContainsNode(nx, ny) || _region.GetChamberIndex(nx, ny) >= 0)
            {
                return false;
            }

            int open = 0;
            for (int side = 0; side < MazeDirections.Count; side++)
            {
                open += _region.IsOpen(nx, ny, (MazeDirection)side) ? 1 : 0;
            }

            return open == 1;
        }

        private bool NextToDryPoint(int x, int z)
        {
            const int step = (int)MaxQuadSize;
            for (int dz = -step; dz <= step; dz += step)
            {
                for (int dx = -step; dx <= step; dx += step)
                {
                    if (!_water.IsSunk(x + dx, z + dz))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void FillWalls(int fragmentX, int fragmentY, MeshBuffer buffer)
        {
            _buffer = buffer;
            RectInt tiles = _region.GetFragmentTileRange(fragmentX, fragmentY);
            Vector3 origin = _region.GetFragmentOrigin(fragmentX, fragmentY);

            for (int ty = tiles.yMin; ty < tiles.yMax; ty++)
            {
                for (int tx = tiles.xMin; tx < tiles.xMax; tx++)
                {
                    if (!_region.IsWallTile(tx, ty))
                    {
                        if (_region.IsHideoutRoomTile(tx, ty))
                        {
                            AddHideoutRoof(tx, ty, origin);
                        }
                        else if (_region.HideoutOfDoorTile(tx, ty, out Vector2Int hideout))
                        {
                            AddHideoutDoorway(tx, ty, hideout, origin);
                        }

                        continue;
                    }

                    if (BuildOuterBoundaryFaces || !IsClosingStrip(tx, ty))
                    {
                        AddWallTile(tx, ty, origin);
                        continue;
                    }

                    // The neighbour builds this wall; only the faces toward this region are ours.
                    float height = _region.GetWallHeight(tx, ty);
                    byte tint = Tint(tx, ty);
                    if (ty == _region.TilesY - 1)
                    {
                        AddWallSide(tx, ty, MazeDirection.South, new Vector3(MazeMetrics.TileMin(tx), 0f, MazeMetrics.TileMin(ty)),
                            MazeMetrics.TileSize(tx), height, tint, origin);
                    }

                    if (tx == _region.TilesX - 1)
                    {
                        AddWallSide(tx, ty, MazeDirection.West, new Vector3(MazeMetrics.TileMin(tx), 0f, MazeMetrics.TileMax(ty)),
                            MazeMetrics.TileSize(ty), height, tint, origin);
                    }
                }
            }

            if (!BuildBoundaryDressing)
            {
                return;
            }

            // The dressing of the two boundary strips this region builds.
            if (tiles.yMin == 0)
            {
                for (int tx = tiles.xMin; tx < tiles.xMax; tx++)
                {
                    AddBoundaryDressing(tx, true, origin);
                }
            }

            if (tiles.xMin == 0)
            {
                for (int ty = tiles.yMin; ty < tiles.yMax; ty++)
                {
                    AddBoundaryDressing(ty, false, origin);
                }
            }
        }

        private void FillGround(int fragmentX, int fragmentY, MeshBuffer buffer)
        {
            _buffer = buffer;
            RectInt tiles = _region.GetFragmentTileRange(fragmentX, fragmentY);
            Vector3 origin = _region.GetFragmentOrigin(fragmentX, fragmentY);

            _soilCacheX = Mathf.RoundToInt(origin.x / MaxQuadSize);
            _soilCacheZ = Mathf.RoundToInt(origin.z / MaxQuadSize);
            for (int i = 0; i < _soilCache.Length; i++)
            {
                _soilCache[i] = -1f;
            }

            for (int ty = tiles.yMin; ty < tiles.yMax; ty++)
            {
                for (int tx = tiles.xMin; tx < tiles.xMax; tx++)
                {
                    // The floor of a gateway in the closing strip belongs to the neighbour.
                    if (_region.IsFloorTile(tx, ty) && (BuildOuterBoundaryFaces || !IsClosingStrip(tx, ty)))
                    {
                        AddGroundTile(tx, ty, origin);
                    }
                }
            }
        }

        private bool IsClosingStrip(int tx, int ty)
        {
            return tx == _region.TilesX - 1 || ty == _region.TilesY - 1;
        }

        // ---- Boundary walls ----

        // One tile of the south strip (alongX) or of the west strip: its share of the base
        // course, a buttress on every second pillar, or the gatehouse if it is the gate tile.
        private void AddBoundaryDressing(int tile, bool alongX, Vector3 origin)
        {
            int tx = alongX ? tile : 0;
            int ty = alongX ? 0 : tile;
            float a0 = MazeMetrics.TileMin(tile);
            float a1 = MazeMetrics.TileMax(tile);
            float boundary = _region.GetWallHeight(alongX ? 0 : tx, alongX ? ty : 0);
            byte tint = Tint(tx, ty);

            if (_region.IsFloorTile(tx, ty))
            {
                AddGateway(a0, a1, alongX, tint, origin);
                return;
            }

            float height = _region.GetWallHeight(tx, ty);
            float plinth = Mathf.Min(PlinthHeight, height);
            AddStripBox(a0, a1, -PlinthDepth, 0f, 0f, plinth, alongX, FaceSouth | FaceTop, plinth, OutsideBaseOpenness, tint, origin);
            AddStripBox(a0, a1, MazeMetrics.WallThickness, MazeMetrics.WallThickness + PlinthDepth, 0f, plinth, alongX,
                FaceNorth | FaceTop, plinth, OutsideBaseOpenness, tint, origin);

            // Buttresses stand on pillars; the pillars next to a gateway carry the gatehouse instead.
            bool pillar = (tile & 1) == 0;
            int tiles = alongX ? _region.TilesX : _region.TilesY;
            if (!pillar || tile % ButtressEveryTiles != 0 || tile == tiles - 1 || IsGateTileOfStrip(tile - 1, alongX) || IsGateTileOfStrip(tile + 1, alongX))
            {
                return;
            }

            float top = Mathf.Min(ButtressHeight, height - 1f);
            if (top <= plinth)
            {
                return;
            }

            const int sides = FaceEast | FaceWest | FaceTop;
            AddStripBox(a0, a1, -ButtressDepth, 0f, 0f, top, alongX, sides | FaceSouth, top, OutsideBaseOpenness, tint, origin);
            AddStripBox(a0, a1, MazeMetrics.WallThickness, MazeMetrics.WallThickness + ButtressDepth, 0f, top, alongX,
                sides | FaceNorth, top, OutsideBaseOpenness, tint, origin);
        }

        private bool IsGateTileOfStrip(int tile, bool alongX)
        {
            return alongX ? _region.IsFloorTile(tile, 0) : _region.IsFloorTile(0, tile);
        }

        // A gatehouse: two piers flanking the opening, proud of the wall on both faces, and a
        // round arch between them that springs from imposts on the piers at the height of the
        // opening (GateWallHeight), so nothing over the passage comes lower than before. On each
        // face a ring of voussoirs and a keystone stand proud of the spandrels; a barrel vault
        // carries the arch through the wall, and above the frame the wall itself is carried
        // over the opening.
        private void AddGateway(float a0, float a1, bool alongX, byte tint, Vector3 origin)
        {
            RegionSettings settings = _region.Settings;
            float wallTop = settings.BoundaryWallHeight;
            float halfSpan = (a1 - a0) * 0.5f;
            float spring = Mathf.Min(settings.GateWallHeight, wallTop - halfSpan - ArchRingWidth - KeystoneRise - 1f);
            float crown = spring + halfSpan;
            float frameTop = Mathf.Min(crown + GateFrameHeight, wallTop);
            float near = -GatePierDepth;
            float far = MazeMetrics.WallThickness + GatePierDepth;
            float inner = MazeMetrics.WallThickness;
            float dark = TileRasterizer.GateOpenness;

            // Piers: the parts that stand proud of the wall, on both faces. Their sides toward
            // the passage stop at the springing, where the arch takes over.
            AddStripBox(a0 - GatePierWidth, a0, near, 0f, 0f, frameTop, alongX, FaceWest | FaceTop | FaceSouth, frameTop, dark, tint, origin);
            AddStripBox(a0 - GatePierWidth, a0, near, 0f, 0f, spring, alongX, FaceEast, frameTop, dark, tint, origin);
            AddStripBox(a0 - GatePierWidth, a0, inner, far, 0f, frameTop, alongX, FaceWest | FaceTop | FaceNorth, frameTop, dark, tint, origin);
            AddStripBox(a0 - GatePierWidth, a0, inner, far, 0f, spring, alongX, FaceEast, frameTop, dark, tint, origin);
            AddStripBox(a1, a1 + GatePierWidth, near, 0f, 0f, frameTop, alongX, FaceEast | FaceTop | FaceSouth, frameTop, dark, tint, origin);
            AddStripBox(a1, a1 + GatePierWidth, near, 0f, 0f, spring, alongX, FaceWest, frameTop, dark, tint, origin);
            AddStripBox(a1, a1 + GatePierWidth, inner, far, 0f, frameTop, alongX, FaceEast | FaceTop | FaceNorth, frameTop, dark, tint, origin);
            AddStripBox(a1, a1 + GatePierWidth, inner, far, 0f, spring, alongX, FaceWest, frameTop, dark, tint, origin);

            // The tops of the frame over the arch.
            AddStripBox(a0, a1, near, 0f, spring, frameTop, alongX, FaceTop, frameTop, dark, tint, origin);
            AddStripBox(a0, a1, inner, far, spring, frameTop, alongX, FaceTop, frameTop, dark, tint, origin);

            // Imposts: a moulded block on each pier under the ends of the ring.
            const int impost = FaceEast | FaceWest | FaceTop | FaceBottom;
            float impostBottom = spring - ImpostHeight;
            AddStripBox(a0 - GatePierWidth, a0, near - ImpostDepth, near, impostBottom, spring, alongX, impost | FaceSouth, frameTop, dark, tint, origin);
            AddStripBox(a1, a1 + GatePierWidth, near - ImpostDepth, near, impostBottom, spring, alongX, impost | FaceSouth, frameTop, dark, tint, origin);
            AddStripBox(a0 - GatePierWidth, a0, far, far + ImpostDepth, impostBottom, spring, alongX, impost | FaceNorth, frameTop, dark, tint, origin);
            AddStripBox(a1, a1 + GatePierWidth, far, far + ImpostDepth, impostBottom, spring, alongX, impost | FaceNorth, frameTop, dark, tint, origin);

            // The arch: the barrel vault through the whole depth, then the spandrels, the ring
            // and its outer edge on each face.
            _gateAlongX = alongX;
            _gateTop = frameTop;
            _gateTint = tint;
            _gateOrigin = origin;
            _archCentre = (a0 + a1) * 0.5f;
            _archSpring = spring;
            _archRadius = halfSpan;
            PrepareArchAngles(halfSpan, frameTop - spring);
            AddArchBarrel(near - ArchRingDepth, far + ArchRingDepth);
            AddArchFace(near, -1f, frameTop);
            AddArchFace(far, 1f, frameTop);

            // The keystone at the crown, standing out of the ring and dropping below it.
            const int key = FaceEast | FaceWest | FaceTop | FaceBottom;
            float k0 = _archCentre - KeystoneWidth * 0.5f;
            float k1 = _archCentre + KeystoneWidth * 0.5f;
            float keyBottom = crown - KeystoneDrop;
            float keyTop = crown + ArchRingWidth + KeystoneRise;
            AddStripBox(k0, k1, near - KeystoneDepth, near, keyBottom, keyTop, alongX, key | FaceSouth, frameTop, dark, tint, origin);
            AddStripBox(k0, k1, far, far + KeystoneDepth, keyBottom, keyTop, alongX, key | FaceNorth, frameTop, dark, tint, origin);

            // The wall above the gatehouse.
            if (wallTop > frameTop)
            {
                AddStripBox(a0, a1, 0f, inner, frameTop, wallTop, alongX, FaceSouth | FaceNorth | FaceTop, wallTop, 1f, tint, origin);
            }
        }

        // ---- Hideouts ----

        // The edge tile in front of a hideout, walled up around a doorway. The infill is set a
        // little back from both faces of the wall and runs a little into the pillars at its
        // ends, and its top stays a step below the lower of them, so it shares no edge with
        // the walls or the ground and leaves no T-junction. Its two faces are one row of
        // quads each, broken at the same levels as the reveals and the soffit of the opening.
        // The door leaf itself is gameplay's (IWorld.Hideouts).
        private void AddHideoutDoorway(int tx, int ty, Vector2Int hideout, Vector3 origin)
        {
            // Odd x: the tile lies between two nodes along y and runs along x; else the reverse.
            bool alongX = (tx & 1) == 1;
            float a0 = MazeMetrics.TileMin(alongX ? tx : ty) - HideoutInfillOverlap;
            float a1 = MazeMetrics.TileMax(alongX ? tx : ty) + HideoutInfillOverlap;
            float c0 = MazeMetrics.TileMin(alongX ? ty : tx) + HideoutDoorRecess;
            float c1 = MazeMetrics.TileMax(alongX ? ty : tx) - HideoutDoorRecess;
            float middle = MazeMetrics.TileCenter(alongX ? tx : ty);
            float o0 = middle - HideoutDoorWidth * 0.5f;
            float o1 = middle + HideoutDoorWidth * 0.5f;
            const float door = HideoutDoorHeight;

            float left = alongX ? _region.GetWallHeight(tx - 1, ty) : _region.GetWallHeight(tx, ty - 1);
            float right = alongX ? _region.GetWallHeight(tx + 1, ty) : _region.GetWallHeight(tx, ty + 1);
            float top = Mathf.Max(Mathf.Min(left, right) - HideoutInfillStep, HideoutRoofHeight + HideoutRoofThickness + 0.5f);

            // The room lies on the side of smaller c when the hideout is the first of the two nodes.
            bool roomFirst = alongX ? hideout.y == (ty >> 1) - 1 : hideout.x == (tx >> 1) - 1;
            Vector2Int front = MazeDirections.Step(hideout, _region.GetHideoutDoor(hideout.x, hideout.y));
            float outsideOpenness = _region.GetSkyOpenness(MazeMetrics.NodeToTile(front.x), MazeMetrics.NodeToTile(front.y));
            float dark = TileRasterizer.HideoutOpenness;
            byte tint = Tint(tx, ty);

            _doorAlongX = alongX;
            _doorTint = tint;
            _doorOrigin = origin;
            _doorTop = top;

            // Every 2 m, the head of the opening and the top: all the faces break at these.
            _doorLevels[0] = 0f;
            _doorLevels[1] = top;
            int count = 2;
            for (float level = MaxQuadSize; level < top - LevelEpsilon; level += MaxQuadSize)
            {
                count = InsertLevel(_doorLevels, count, level);
            }

            count = InsertLevel(_doorLevels, count, door);

            Vector3 across = alongX ? Vector3.forward : Vector3.right;
            Vector3 along = alongX ? Vector3.right : Vector3.forward;
            float outsideC = roomFirst ? c1 : c0;
            float insideC = roomFirst ? c0 : c1;
            Vector3 outward = roomFirst ? across : -across;

            for (int i = 0; i + 1 < count; i++)
            {
                float y0 = _doorLevels[i];
                float y1 = _doorLevels[i + 1];
                bool aboveDoor = y0 >= door - LevelEpsilon;

                // Both faces of the infill, beside the opening and, above its head, over it.
                AddDoorwayStrip(a0, o0, outsideC, y0, y1, outward, outsideOpenness);
                AddDoorwayStrip(o1, a1, outsideC, y0, y1, outward, outsideOpenness);
                AddDoorwayStrip(a0, o0, insideC, y0, y1, -outward, dark);
                AddDoorwayStrip(o1, a1, insideC, y0, y1, -outward, dark);
                if (aboveDoor)
                {
                    AddDoorwayStrip(o0, o1, outsideC, y0, y1, outward, outsideOpenness);
                    AddDoorwayStrip(o0, o1, insideC, y0, y1, -outward, dark);
                }
                else
                {
                    // The reveals: the sides of the opening.
                    AddDoorwayReveal(o0, c0, c1, y0, y1, along, dark);
                    AddDoorwayReveal(o1, c0, c1, y0, y1, -along, dark);
                }
            }

            // The soffit under the head and the top, split where the faces break.
            AddDoorwayCap(o0, o1, c0, c1, door, false, dark);
            AddDoorwayCap(a0, o0, c0, c1, top, true, 1f);
            AddDoorwayCap(o0, o1, c0, c1, top, true, 1f);
            AddDoorwayCap(o1, a1, c0, c1, top, true, 1f);
        }

        private Vector3 DoorPoint(float a, float y, float c)
        {
            return _doorAlongX ? new Vector3(a, y, c) : new Vector3(c, y, a);
        }

        // One quad of a face of the infill, in the plane at `c`, looking along `normal`.
        private void AddDoorwayStrip(float aFrom, float aTo, float c, float y0, float y1, Vector3 normal, float baseOpenness)
        {
            AddVerticalQuad(DoorPoint(aFrom, y0, c), DoorPoint(aTo, y0, c), y1 - y0, normal, baseOpenness);
        }

        // One quad of a side of the opening, in the plane at `a`, looking along `normal`.
        private void AddDoorwayReveal(float a, float c0, float c1, float y0, float y1, Vector3 normal, float baseOpenness)
        {
            AddVerticalQuad(DoorPoint(a, y0, c0), DoorPoint(a, y0, c1), y1 - y0, normal, baseOpenness);
        }

        // A vertical quad standing on the segment from p to q.
        private void AddVerticalQuad(Vector3 p, Vector3 q, float height, Vector3 normal, float baseOpenness)
        {
            Vector3 right = Vector3.Cross(normal, Vector3.up);
            if (Vector3.Dot(q - p, right) < 0f)
            {
                (p, q) = (q, p);
            }

            AddFace(p, right, Vector3.Distance(p, q), Vector3.up, height, normal, _doorTop, baseOpenness, _doorTint, _doorOrigin);
        }

        // A horizontal quad over a × c at height y, looking up or down.
        private void AddDoorwayCap(float a0, float a1, float c0, float c1, float y, bool up, float baseOpenness)
        {
            Vector3 min = DoorPoint(a0, y, c0);
            Vector3 max = DoorPoint(a1, y, c1);
            float width = max.x - min.x;
            float depth = max.z - min.z;
            if (up)
            {
                AddFace(min, Vector3.right, width, Vector3.forward, depth, Vector3.up, _doorTop, baseOpenness, _doorTint, _doorOrigin);
            }
            else
            {
                AddFace(new Vector3(min.x, y, max.z), Vector3.right, width, Vector3.back, depth, Vector3.down, _doorTop, baseOpenness, _doorTint, _doorOrigin);
            }
        }

        // A stone slab over the room of a hideout. It runs a little into the walls around it
        // and into the infill of the doorway, so it shares no edge with them.
        private void AddHideoutRoof(int tx, int ty, Vector3 origin)
        {
            const float overlap = HideoutRoofOverlap;
            var min = new Vector3(MazeMetrics.TileMin(tx) - overlap, HideoutRoofHeight, MazeMetrics.TileMin(ty) - overlap);
            var max = new Vector3(MazeMetrics.TileMax(tx) + overlap, HideoutRoofHeight + HideoutRoofThickness, MazeMetrics.TileMax(ty) + overlap);
            AddBox(min, max, FaceTop | FaceBottom, max.y, TileRasterizer.HideoutOpenness, Tint(tx, ty), origin);
        }

        // ---- The arch of a gatehouse ----

        // A point or a direction given in the frame of the boundary strip being built
        // (see AddStripBox), in region space.
        private Vector3 GatePoint(float a, float y, float c)
        {
            return _gateAlongX ? new Vector3(a, y, c) : new Vector3(c, y, a);
        }

        // The angles of the joints of the arch: evenly spaced from pi down to 0, with the two
        // directions that point at the upper corners of the frame put in, so that the
        // spandrels, which are fanned from the centre of the arch, reach the corners exactly.
        private void PrepareArchAngles(float halfSpan, float height)
        {
            float right = Mathf.Atan2(height, halfSpan);
            float left = Mathf.PI - right;
            int corner = 0;
            _archCount = 0;
            for (int i = 0; i <= ArchSegments; i++)
            {
                float angle = Mathf.PI * (1f - (float)i / ArchSegments);
                while (corner < 2)
                {
                    float cornerAngle = corner == 0 ? left : right;
                    if (cornerAngle > angle + ArchAngleSnap)
                    {
                        _archAngles[_archCount++] = cornerAngle;
                        corner++;
                    }
                    else if (cornerAngle > angle - ArchAngleSnap)
                    {
                        angle = cornerAngle;
                        corner++;
                    }
                    else
                    {
                        break;
                    }
                }

                _archAngles[_archCount++] = angle;
            }
        }

        // The underside of the arch, a half cylinder from c0 to c1 across the wall. uv: (across,
        // length along the arch from the a0 springing), so the courses run through the passage.
        private void AddArchBarrel(float c0, float c1)
        {
            float r = _archRadius;
            for (int k = 0; k < _archCount; k++)
            {
                float angle = _archAngles[k];
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                float a = _archCentre + r * cos;
                float y = _archSpring + r * sin;
                Vector3 normal = GatePoint(-cos, -sin, 0f);
                Vector3 tangent = GatePoint(0f, 0f, 1f);
                Vector3 bitangent = GatePoint(sin, -cos, 0f);
                float length = (Mathf.PI - angle) * r;
                _archPointA[k] = GatePoint(a, y, c0);
                _archPointB[k] = GatePoint(a, y, c1);
                _archRowA[k] = AddGateVertex(_archPointA[k], normal, tangent, bitangent, new Vector2(c0, length), TileRasterizer.GateOpenness);
                _archRowB[k] = AddGateVertex(_archPointB[k], normal, tangent, bitangent, new Vector2(c1, length), TileRasterizer.GateOpenness);
            }

            EmitArchRows(ArchIntrados, Vector3.zero);
        }

        // One face of the arch: `face` is the across coordinate of the piers' face and
        // `outward` the side it looks to (-1 or +1). The spandrels fill the frame from the arch
        // to its edges on the plane of the piers; the ring of voussoirs stands ArchRingDepth
        // proud of them, with its stone courses following the arch.
        private void AddArchFace(float face, float outward, float top)
        {
            float r = _archRadius;
            float ringOuter = r + ArchRingWidth;
            float ringMiddle = r + ArchRingWidth * 0.5f;
            float ring = face + outward * ArchRingDepth;
            float height = top - _archSpring;
            float dark = TileRasterizer.GateOpenness;
            Vector3 normal = GatePoint(0f, 0f, outward);
            Vector3 right = Vector3.Cross(normal, Vector3.up);

            // Spandrels, with the uv of the wall faces around them (along, height).
            for (int k = 0; k < _archCount; k++)
            {
                float angle = _archAngles[k];
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                float reach = float.MaxValue;
                if (Mathf.Abs(cos) > 1e-4f)
                {
                    reach = Mathf.Min(reach, r / Mathf.Abs(cos));
                }

                if (sin > 1e-4f)
                {
                    reach = Mathf.Min(reach, height / sin);
                }

                Vector3 arc = GatePoint(_archCentre + r * cos, _archSpring + r * sin, face);
                Vector3 edge = GatePoint(_archCentre + reach * cos, _archSpring + reach * sin, face);
                _archPointA[k] = arc;
                _archPointB[k] = edge;
                _archRowA[k] = AddGateVertex(arc, normal, right, Vector3.up, new Vector2(Vector3.Dot(arc, right), arc.y), Mathf.Lerp(dark, 1f, arc.y / top));
                _archRowB[k] = AddGateVertex(edge, normal, right, Vector3.up, new Vector2(Vector3.Dot(edge, right), edge.y), Mathf.Lerp(dark, 1f, edge.y / top));
            }

            EmitArchRows(ArchFlat, normal);

            // The face of the ring: uv (length along the arch, distance out from its inner edge).
            for (int k = 0; k < _archCount; k++)
            {
                float angle = _archAngles[k];
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                Vector3 tangent = GatePoint(sin, -cos, 0f);
                Vector3 bitangent = GatePoint(cos, sin, 0f);
                float length = (Mathf.PI - angle) * ringMiddle;
                Vector3 innerPoint = GatePoint(_archCentre + r * cos, _archSpring + r * sin, ring);
                Vector3 outerPoint = GatePoint(_archCentre + ringOuter * cos, _archSpring + ringOuter * sin, ring);
                _archPointA[k] = innerPoint;
                _archPointB[k] = outerPoint;
                _archRowA[k] = AddGateVertex(innerPoint, normal, tangent, bitangent, new Vector2(length, 0f), Mathf.Lerp(dark, 1f, innerPoint.y / top));
                _archRowB[k] = AddGateVertex(outerPoint, normal, tangent, bitangent, new Vector2(length, ArchRingWidth), Mathf.Lerp(dark, 1f, outerPoint.y / top));
            }

            EmitArchRows(ArchFlat, normal);

            // The outer edge of the ring, back to the spandrels.
            for (int k = 0; k < _archCount; k++)
            {
                float angle = _archAngles[k];
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                Vector3 radial = GatePoint(cos, sin, 0f);
                Vector3 tangent = GatePoint(sin, -cos, 0f);
                float length = (Mathf.PI - angle) * ringOuter;
                Vector3 backPoint = GatePoint(_archCentre + ringOuter * cos, _archSpring + ringOuter * sin, face);
                Vector3 frontPoint = GatePoint(_archCentre + ringOuter * cos, _archSpring + ringOuter * sin, ring);
                float openness = Mathf.Lerp(dark, 1f, backPoint.y / top);
                _archPointA[k] = backPoint;
                _archPointB[k] = frontPoint;
                _archRowA[k] = AddGateVertex(backPoint, radial, tangent, normal, new Vector2(length, 0f), openness);
                _archRowB[k] = AddGateVertex(frontPoint, radial, tangent, normal, new Vector2(length, ArchRingDepth), openness);
            }

            EmitArchRows(ArchExtrados, Vector3.zero);
        }

        // The quads between the two rows of the arch, facing `flatNormal` (ArchFlat) or the axis
        // of the arch (ArchIntrados) or away from it (ArchExtrados).
        private void EmitArchRows(int kind, Vector3 flatNormal)
        {
            for (int k = 0; k + 1 < _archCount; k++)
            {
                Vector3 normal = flatNormal;
                if (kind != ArchFlat)
                {
                    float middle = (_archAngles[k] + _archAngles[k + 1]) * 0.5f;
                    float sign = kind == ArchIntrados ? -1f : 1f;
                    normal = GatePoint(Mathf.Cos(middle) * sign, Mathf.Sin(middle) * sign, 0f);
                }

                EmitGateTriangle(_archRowA[k], _archRowB[k], _archRowB[k + 1], _archPointA[k], _archPointB[k], _archPointB[k + 1], normal);
                EmitGateTriangle(_archRowA[k], _archRowB[k + 1], _archRowA[k + 1], _archPointA[k], _archPointB[k + 1], _archPointA[k + 1], normal);
            }
        }

        // A vertex of the arch, in region space, with the colours of the gatehouse: openness as
        // given, the tint of its tile and the depth below the top of the frame.
        private int AddGateVertex(Vector3 position, Vector3 normal, Vector3 tangent, Vector3 bitangent, Vector2 uv, float openness)
        {
            float sign = Vector3.Dot(Vector3.Cross(normal, tangent), bitangent) >= 0f ? 1f : -1f;
            byte depth = ToByte((_gateTop - position.y) / TopDepthRange);
            var color = new Color32(ToByte(openness), _gateTint, Moss(position.x, position.y, position.z), depth);
            return _buffer.AddVertex(position - _gateOrigin, normal, new Vector4(tangent.x, tangent.y, tangent.z, sign), uv, color);
        }

        // One triangle wound to face `normal`; slivers with no area (where the spandrels meet
        // the springing) are left out.
        private void EmitGateTriangle(int a, int b, int c, Vector3 pa, Vector3 pb, Vector3 pc, Vector3 normal)
        {
            Vector3 cross = Vector3.Cross(pb - pa, pc - pa);
            if (cross.sqrMagnitude < 1e-8f)
            {
                return;
            }

            if (Vector3.Dot(cross, normal) >= 0f)
            {
                _buffer.AddTriangle(a, b, c);
            }
            else
            {
                _buffer.AddTriangle(a, c, b);
            }
        }

        // A box given in the frame of a boundary strip: `a` runs along the wall, `c` across it
        // from the strip's outer face (0) to its inner face (the wall thickness). Faces are
        // named as for the south strip, where along is +X and across is +Z.
        private void AddStripBox(float a0, float a1, float c0, float c1, float y0, float y1, bool alongX, int faces,
            float top, float baseOpenness, byte tint, Vector3 origin)
        {
            if (alongX)
            {
                AddBox(new Vector3(a0, y0, c0), new Vector3(a1, y1, c1), faces, top, baseOpenness, tint, origin);
                return;
            }

            // The west strip: along is +Z, across is +X.
            int mapped = faces & (FaceTop | FaceBottom);
            mapped |= (faces & FaceEast) != 0 ? FaceNorth : 0;
            mapped |= (faces & FaceWest) != 0 ? FaceSouth : 0;
            mapped |= (faces & FaceNorth) != 0 ? FaceEast : 0;
            mapped |= (faces & FaceSouth) != 0 ? FaceWest : 0;
            AddBox(new Vector3(c0, y0, a0), new Vector3(c1, y1, a1), mapped, top, baseOpenness, tint, origin);
        }

        // The chosen faces of an axis-aligned box in region space. Vertex colours follow the
        // rules of the walls: openness rising from the base value to 1 at `top`, and the depth
        // below `top` in the alpha.
        private void AddBox(Vector3 min, Vector3 max, int faces, float top, float baseOpenness, byte tint, Vector3 origin)
        {
            Vector3 size = max - min;
            if ((faces & FaceNorth) != 0)
            {
                AddFace(new Vector3(max.x, min.y, max.z), Vector3.left, size.x, Vector3.up, size.y, Vector3.forward, top, baseOpenness, tint, origin);
            }

            if ((faces & FaceSouth) != 0)
            {
                AddFace(new Vector3(min.x, min.y, min.z), Vector3.right, size.x, Vector3.up, size.y, Vector3.back, top, baseOpenness, tint, origin);
            }

            if ((faces & FaceEast) != 0)
            {
                AddFace(new Vector3(max.x, min.y, min.z), Vector3.forward, size.z, Vector3.up, size.y, Vector3.right, top, baseOpenness, tint, origin);
            }

            if ((faces & FaceWest) != 0)
            {
                AddFace(new Vector3(min.x, min.y, max.z), Vector3.back, size.z, Vector3.up, size.y, Vector3.left, top, baseOpenness, tint, origin);
            }

            if ((faces & FaceTop) != 0)
            {
                AddFace(new Vector3(min.x, max.y, min.z), Vector3.right, size.x, Vector3.forward, size.z, Vector3.up, top, baseOpenness, tint, origin);
            }

            if ((faces & FaceBottom) != 0)
            {
                AddFace(new Vector3(min.x, min.y, max.z), Vector3.right, size.x, Vector3.back, size.z, Vector3.down, top, baseOpenness, tint, origin);
            }
        }

        // A rectangle of quads no larger than MaxQuadSize. The face looks toward cross(up, right).
        private void AddFace(Vector3 corner, Vector3 right, float width, Vector3 up, float height, Vector3 normal,
            float top, float baseOpenness, byte tint, Vector3 origin)
        {
            if (width <= 0f || height <= 0f)
            {
                return;
            }

            int columns = Mathf.CeilToInt(width / MaxQuadSize - LevelEpsilon);
            int rows = Mathf.CeilToInt(height / MaxQuadSize - LevelEpsilon);
            float stepWidth = width / columns;
            float stepHeight = height / rows;
            var tangent = new Vector4(right.x, right.y, right.z, -1f);
            bool vertical = Mathf.Abs(normal.y) < 0.5f;

            int first = _buffer.VertexCount;
            for (int row = 0; row <= rows; row++)
            {
                for (int column = 0; column <= columns; column++)
                {
                    Vector3 position = corner + right * (column * stepWidth) + up * (row * stepHeight);
                    float openness = normal.y > 0.5f ? 1f : Mathf.Lerp(baseOpenness, 1f, Mathf.Clamp01(position.y / top));
                    if (normal.y < -0.5f)
                    {
                        openness = baseOpenness;
                    }

                    byte depth = normal.y > 0.5f ? (byte)0 : ToByte((top - position.y) / TopDepthRange);
                    var color = new Color32(ToByte(openness), tint, Moss(position.x, position.y, position.z), depth);
                    Vector2 uv = vertical ? new Vector2(Vector3.Dot(position, right), position.y) : new Vector2(position.x, position.z);
                    _buffer.AddVertex(position - origin, normal, tangent, uv, color);
                }
            }

            _buffer.AddGridQuads(first, columns, rows);
        }

        private void AddGroundTile(int tx, int ty, Vector3 origin)
        {
            float x0 = MazeMetrics.TileMin(tx);
            float z0 = MazeMetrics.TileMin(ty);
            int columns = Mathf.CeilToInt(MazeMetrics.TileSize(tx) / MaxQuadSize);
            int rows = Mathf.CeilToInt(MazeMetrics.TileSize(ty) / MaxQuadSize);

            // A tile the basin of a cistern reaches into is built cell by cell: the cells
            // inside the rim step down, the others are ordinary floor.
            WaterPool pool = _field.PoolOf(_region.GetChamberIndexAtTile(tx, ty));
            if (pool != null && x0 < pool.Max.x && MazeMetrics.TileMax(tx) > pool.Min.x && z0 < pool.Max.y && MazeMetrics.TileMax(ty) > pool.Min.y)
            {
                for (int row = 0; row < rows; row++)
                {
                    for (int column = 0; column < columns; column++)
                    {
                        float cellX = x0 + column * MaxQuadSize;
                        float cellZ = z0 + row * MaxQuadSize;
                        bool inside = cellX > pool.Min.x - LevelEpsilon && cellX + MaxQuadSize < pool.Max.x + LevelEpsilon
                            && cellZ > pool.Min.y - LevelEpsilon && cellZ + MaxQuadSize < pool.Max.y + LevelEpsilon;
                        if (inside)
                        {
                            AddBasinCell(cellX, cellZ, pool, origin);
                        }
                        else
                        {
                            AddGroundCell(cellX, cellZ, origin);
                        }
                    }
                }

                return;
            }
            float stepX = MazeMetrics.TileSize(tx) / columns;
            float stepZ = MazeMetrics.TileSize(ty) / rows;

            int first = _buffer.VertexCount;
            for (int row = 0; row <= rows; row++)
            {
                for (int column = 0; column <= columns; column++)
                {
                    float x = x0 + column * stepX;
                    float z = z0 + row * stepZ;
                    var color = new Color32(ToByte(SampleOpenness(x, z)), ToByte(SampleChamber(x, z)), Moss(x, 0f, z), Clearance(x, z));
                    if (_water != null)
                    {
                        AddMarshGroundVertex(x, z, origin, color);
                        continue;
                    }

                    AddDryGroundVertex(x, z, origin, color);
                }
            }

            _buffer.AddGridQuads(first, columns, rows);
        }

        // A ground vertex in a region with standing water: at the height of the lattice point,
        // facing up the slope, with mud instead of paving under the water and on its bank.
        private void AddMarshGroundVertex(float x, float z, Vector3 origin, Color32 color)
        {
            int xm = Mathf.RoundToInt(x);
            int zm = Mathf.RoundToInt(z);
            const int step = (int)MaxQuadSize;
            float height = _water.LatticeHeight(xm, zm);
            float slopeX = (_water.LatticeHeight(xm + step, zm) - _water.LatticeHeight(xm - step, zm)) / (2f * step);
            float slopeZ = (_water.LatticeHeight(xm, zm + step) - _water.LatticeHeight(xm, zm - step)) / (2f * step);
            Vector3 normal = new Vector3(-slopeX, 1f, -slopeZ).normalized;
            float soil = Soil(x, z);
            if (height < 0f)
            {
                soil = 1f;
            }
            else if (_water.IsBank(xm, zm))
            {
                soil = Mathf.Max(soil, BankSoil);
            }

            _buffer.AddVertex(new Vector3(x - origin.x, height, z - origin.z), normal, s_tangentX, new Vector2(x, z), color, new Vector2(soil, 0f));
        }

        // A ground vertex of a region without standing water: on the floor, or in a forest land
        // raised into the drift of leaves at a wall foot, facing up its slope.
        private void AddDryGroundVertex(float x, float z, Vector3 origin, Color32 color)
        {
            float height = 0f;
            Vector3 normal = Vector3.up;
            if (_litterDrift > 0f)
            {
                height = LitterLift(x, z);
                const float step = MaxQuadSize;
                float slopeX = (LitterLift(x + step, z) - LitterLift(x - step, z)) / (2f * step);
                float slopeZ = (LitterLift(x, z + step) - LitterLift(x, z - step)) / (2f * step);
                normal = new Vector3(-slopeX, 1f, -slopeZ).normalized;
            }

            _buffer.AddVertex(new Vector3(x - origin.x, height, z - origin.z), normal, s_tangentX, new Vector2(x, z), color,
                new Vector2(Soil(x, z), 0f));
        }

        /// <summary>
        /// Height of the drifted leaf litter at a point of the 2 m lattice, metres: up to the
        /// land's <see cref="Lands.LandProfile.LitterDrift"/> where the point touches a wall (more in
        /// an inside corner, less at the end of a wall), varied along the wall by the noise,
        /// and 0 away from the walls, at gates, in hideouts and their doorways, and in cisterns.
        /// </summary>
        internal float LitterLift(float x, float z)
        {
            if (_litterDrift <= 0f)
            {
                return 0f;
            }

            AxisTiles(Mathf.RoundToInt(x), out int ax, out int bx);
            AxisTiles(Mathf.RoundToInt(z), out int az, out int bz);
            int walls = (IsWall(ax, az) ? 1 : 0) + (IsWall(bx, az) ? 1 : 0) + (IsWall(ax, bz) ? 1 : 0) + (IsWall(bx, bz) ? 1 : 0);
            if (walls == 0 || Keeps(ax, az) || Keeps(bx, az) || Keeps(ax, bz) || Keeps(bx, bz))
            {
                return 0f;
            }

            float noise = Mathf.Clamp01(MossNoise(_mossSeed, x * 1.7f + _noiseOffset.x + 41.3f, 3.1f, z * 1.7f + _noiseOffset.y - 17.9f));
            float shape = walls >= 3 ? 1.6f : walls == 1 ? 0.55f : 1f;
            return _litterDrift * shape * (0.25f + 0.75f * noise * noise * (3f - 2f * noise));
        }

        // Floor tiles where the litter must not rise: gateways, hideout rooms and doorways (the
        // door and its NavMesh link sit on the bare floor) and the basin of a cistern.
        private bool Keeps(int tx, int ty)
        {
            if (tx == int.MinValue || ty == int.MinValue || !_region.IsFloorTile(tx, ty))
            {
                return false;
            }

            return _region.IsBoundaryTile(tx, ty) || _region.IsHideoutRoomTile(tx, ty) || _region.IsHideoutDoorTile(tx, ty)
                || _region.IsUntouchedTile(tx, ty)
                || _field.PoolOf(_region.GetChamberIndexAtTile(tx, ty)) != null;
        }

        /// <summary>Soil weight of the dry points at the edge of standing water: a muddy bank.</summary>
        public const float BankSoil = 0.75f;

        // One 2 m cell of ordinary floor with its own four vertices.
        private void AddGroundCell(float x0, float z0, Vector3 origin)
        {
            int first = _buffer.VertexCount;
            for (int i = 0; i < 4; i++)
            {
                float x = x0 + (i & 1) * MaxQuadSize;
                float z = z0 + (i >> 1) * MaxQuadSize;
                var color = new Color32(ToByte(SampleOpenness(x, z)), ToByte(SampleChamber(x, z)), Moss(x, 0f, z), Clearance(x, z));
                AddDryGroundVertex(x, z, origin, color);
            }

            _buffer.AddGridQuads(first, 1, 1);
        }

        // ---- The basin of a cistern ----

        // One 2 m cell inside the rim of a basin. Away from the rim it is a piece of the flat
        // bottom. A cell at the rim holds, from the rim inward, the coping at floor level and
        // the steps down, as strips along the rim; a corner cell holds them as nested L shapes.
        // Every edge of these pieces ends on a vertex of the neighbouring piece or cell, so
        // the basin has no T-junctions with itself or with the floor around it.
        private void AddBasinCell(float x0, float z0, WaterPool pool, Vector3 origin)
        {
            float x1 = x0 + MaxQuadSize;
            float z1 = z0 + MaxQuadSize;
            bool west = x0 < pool.Min.x + LevelEpsilon;
            bool east = x1 > pool.Max.x - LevelEpsilon;
            bool south = z0 < pool.Min.y + LevelEpsilon;
            bool north = z1 > pool.Max.y - LevelEpsilon;

            _basinX = x0;
            _basinZ = z0;
            _basinOpenness[0] = SampleOpenness(x0, z0);
            _basinOpenness[1] = SampleOpenness(x1, z0);
            _basinOpenness[2] = SampleOpenness(x0, z1);
            _basinOpenness[3] = SampleOpenness(x1, z1);
            _basinOrigin = origin;

            // Local axes: u runs inward from the west or east rim, v from the south or north rim.
            bool stepsU = west || east;
            bool stepsV = south || north;
            _basinCorner = new Vector3(east ? x1 : x0, 0f, north ? z1 : z0);
            _basinU = east ? Vector3.left : Vector3.right;
            _basinV = north ? Vector3.back : Vector3.forward;

            if (!stepsU && !stepsV)
            {
                BasinPoint(0, 0f, -WaterPool.Depth, 0f);
                BasinPoint(1, MaxQuadSize, -WaterPool.Depth, 0f);
                BasinPoint(2, MaxQuadSize, -WaterPool.Depth, MaxQuadSize);
                BasinPoint(3, 0f, -WaterPool.Depth, MaxQuadSize);
                AddBasinFace(4, Vector3.up);
                return;
            }

            const float end = MaxQuadSize;
            for (int level = 0; level <= WaterPool.Steps; level++)
            {
                // The band of this level starts `near` from the rim and ends `far` from it.
                float near = level == 0 ? 0f : WaterPool.CopingWidth + (level - 1) * WaterPool.StepDepth;
                float far = level == WaterPool.Steps ? end : WaterPool.CopingWidth + level * WaterPool.StepDepth;
                float y = -level * WaterPool.StepHeight;

                // The riser down to this level from the one above.
                if (level > 0)
                {
                    float above = y + WaterPool.StepHeight;
                    if (stepsV)
                    {
                        float start = stepsU ? near : 0f;
                        BasinPoint(0, start, y, near);
                        BasinPoint(1, end, y, near);
                        BasinPoint(2, end, above, near);
                        BasinPoint(3, start, above, near);
                        AddBasinFace(4, _basinV);
                    }

                    if (stepsU)
                    {
                        float start = stepsV ? near : 0f;
                        BasinPoint(0, near, y, start);
                        BasinPoint(1, near, y, end);
                        BasinPoint(2, near, above, end);
                        BasinPoint(3, near, above, start);
                        AddBasinFace(4, _basinU);
                    }
                }

                if (stepsU && stepsV)
                {
                    if (level == WaterPool.Steps)
                    {
                        BasinPoint(0, near, y, near);
                        BasinPoint(1, end, y, near);
                        BasinPoint(2, end, y, end);
                        BasinPoint(3, near, y, end);
                        AddBasinFace(4, Vector3.up);
                    }
                    else
                    {
                        // An L around the corner, fanned from its outer corner.
                        BasinPoint(0, near, y, near);
                        BasinPoint(1, end, y, near);
                        BasinPoint(2, end, y, far);
                        BasinPoint(3, far, y, far);
                        BasinPoint(4, far, y, end);
                        BasinPoint(5, near, y, end);
                        AddBasinFace(6, Vector3.up);
                    }
                }
                else if (stepsU)
                {
                    BasinPoint(0, near, y, 0f);
                    BasinPoint(1, far, y, 0f);
                    BasinPoint(2, far, y, end);
                    BasinPoint(3, near, y, end);
                    AddBasinFace(4, Vector3.up);
                }
                else
                {
                    BasinPoint(0, 0f, y, near);
                    BasinPoint(1, end, y, near);
                    BasinPoint(2, end, y, far);
                    BasinPoint(3, 0f, y, far);
                    AddBasinFace(4, Vector3.up);
                }
            }
        }

        private void BasinPoint(int index, float u, float y, float v)
        {
            _basinPoints[index] = _basinCorner + _basinU * u + _basinV * v + new Vector3(0f, y, 0f);
        }

        // A flat convex piece (or an L fanned from its first point) of a basin, in region
        // space, facing `normal`. The basin is paved with the slabs of the corridors (chamber
        // weight 0), carries no soil and counts as clear of the walls.
        private void AddBasinFace(int count, Vector3 normal)
        {
            bool top = normal.y > 0.5f;
            Vector3 right = top ? Vector3.right : Vector3.Cross(normal, Vector3.up);
            var tangent = new Vector4(right.x, right.y, right.z, -1f);
            int first = _buffer.VertexCount;
            for (int i = 0; i < count; i++)
            {
                Vector3 point = _basinPoints[i];
                float fx = Mathf.Clamp01((point.x - _basinX) / MaxQuadSize);
                float fz = Mathf.Clamp01((point.z - _basinZ) / MaxQuadSize);
                float openness = Mathf.Lerp(Mathf.Lerp(_basinOpenness[0], _basinOpenness[1], fx), Mathf.Lerp(_basinOpenness[2], _basinOpenness[3], fx), fz);
                var color = new Color32(ToByte(openness), 0, Moss(point.x, point.y, point.z), 255);
                Vector2 uv = top ? new Vector2(point.x, point.z) : new Vector2(Vector3.Dot(point, right), point.y);
                _buffer.AddVertex(point - _basinOrigin, normal, tangent, uv, color, Vector2.zero);
            }

            bool flip = Vector3.Dot(Vector3.Cross(_basinPoints[1] - _basinPoints[0], _basinPoints[2] - _basinPoints[0]), normal) < 0f;
            for (int i = 1; i < count - 1; i++)
            {
                if (flip)
                {
                    _buffer.AddTriangle(first, first + i + 1, first + i);
                }
                else
                {
                    _buffer.AddTriangle(first, first + i, first + i + 1);
                }
            }
        }

        private void AddWallTile(int tx, int ty, Vector3 origin)
        {
            float height = _region.GetWallHeight(tx, ty);
            if (height <= 0f)
            {
                return;
            }

            float x0 = MazeMetrics.TileMin(tx);
            float z0 = MazeMetrics.TileMin(ty);
            float x1 = MazeMetrics.TileMax(tx);
            float z1 = MazeMetrics.TileMax(ty);
            byte tint = Tint(tx, ty);

            // Top face.
            int columns = Mathf.CeilToInt((x1 - x0) / MaxQuadSize);
            int rows = Mathf.CeilToInt((z1 - z0) / MaxQuadSize);
            float stepX = (x1 - x0) / columns;
            float stepZ = (z1 - z0) / rows;
            int first = _buffer.VertexCount;
            for (int row = 0; row <= rows; row++)
            {
                for (int column = 0; column <= columns; column++)
                {
                    float x = x0 + column * stepX;
                    float z = z0 + row * stepZ;
                    var color = new Color32(255, tint, Moss(x, height, z), 0);
                    _buffer.AddVertex(new Vector3(x - origin.x, height, z - origin.z), Vector3.up, s_tangentX, new Vector2(x, z), color);
                }
            }

            _buffer.AddGridQuads(first, columns, rows);

            // Side faces start at the corner that is on the left for someone facing the wall.
            AddWallSide(tx, ty, MazeDirection.North, new Vector3(x1, 0f, z1), x1 - x0, height, tint, origin);
            AddWallSide(tx, ty, MazeDirection.East, new Vector3(x1, 0f, z0), z1 - z0, height, tint, origin);
            AddWallSide(tx, ty, MazeDirection.South, new Vector3(x0, 0f, z0), x1 - x0, height, tint, origin);
            AddWallSide(tx, ty, MazeDirection.West, new Vector3(x0, 0f, z1), z1 - z0, height, tint, origin);
        }

        private void AddWallSide(int tx, int ty, MazeDirection side, Vector3 corner, float width, float height, byte tint, Vector3 origin)
        {
            int neighbourX = tx + MazeDirections.Dx(side);
            int neighbourY = ty + MazeDirections.Dy(side);

            float baseHeight = 0f;
            bool againstFloor = false;
            bool outside = !_region.ContainsTile(neighbourX, neighbourY);
            if (outside)
            {
                if (!BuildOuterBoundaryFaces)
                {
                    return;
                }
            }
            else if (_region.IsFloorTile(neighbourX, neighbourY))
            {
                againstFloor = true;
            }
            else
            {
                // Only the strip that rises above a lower neighbouring wall is visible.
                baseHeight = _region.GetWallHeight(neighbourX, neighbourY);
            }

            if (baseHeight >= height)
            {
                return;
            }

            Vector3 normal = MazeDirections.ToVector3(side);
            Vector3 right = Vector3.Cross(normal, Vector3.up);
            var tangent = new Vector4(right.x, right.y, right.z, -1f);
            int rightX = Mathf.RoundToInt(right.x);
            int rightY = Mathf.RoundToInt(right.z);

            int columns = Mathf.CeilToInt(width / MaxQuadSize);
            float stepWidth = width / columns;

            // One vertical line of vertices per column boundary. Rows break on a world grid of
            // 2 m. The two outer lines also get a vertex at the height of every wall that meets
            // the face at that corner, so neighbouring faces share all their vertices there and
            // no T-junction is left to flicker.
            for (int line = 0; line <= columns; line++)
            {
                float[] levels = _lineLevels[line];
                int count = 0;
                levels[count++] = baseHeight;
                float next = (Mathf.Floor(baseHeight / MaxQuadSize) + 1f) * MaxQuadSize;
                while (next < height - LevelEpsilon)
                {
                    levels[count++] = next;
                    next += MaxQuadSize;
                }

                levels[count++] = height;

                if (line == 0)
                {
                    count = InsertLevel(levels, count, _region.GetWallHeight(tx - rightX, ty - rightY));
                    count = InsertLevel(levels, count, _region.GetWallHeight(neighbourX - rightX, neighbourY - rightY));
                }

                if (line == columns)
                {
                    count = InsertLevel(levels, count, _region.GetWallHeight(tx + rightX, ty + rightY));
                    count = InsertLevel(levels, count, _region.GetWallHeight(neighbourX + rightX, neighbourY + rightY));
                }

                _lineCounts[line] = count;
                _lineStarts[line] = _buffer.VertexCount;

                Vector3 foot = corner + right * (line * stepWidth);
                float u = Vector3.Dot(foot, right);
                float floorOpenness = againstFloor ? SampleOpenness(foot.x, foot.z) : 1f;

                // Project the nearest plume up the wall once per column. Blue normally
                // encodes moss noise. In the dry quarter its upper range carries soot.
                float soot = 0f, fireHeight = 0f;
                if (againstFloor && _region.SootSources != null)
                {
                    var sources = _region.SootSources;
                    for (int i = 0; i < sources.Count; i++)
                    {
                        Vector3 d = sources[i] - foot;
                        float weight = 1f - (d.x * d.x + d.z * d.z) / 30f;
                        if (weight <= soot) continue;
                        soot = weight;
                        fireHeight = sources[i].y;
                    }
                }
                for (int level = 0; level < count; level++)
                {
                    float y = levels[level];
                    float openness;
                    if (outside)
                    {
                        openness = 1f;
                    }
                    else if (againstFloor)
                    {
                        openness = Mathf.Lerp(floorOpenness, 1f, y / height);
                    }
                    else
                    {
                        openness = Mathf.Lerp(StepFaceOpenness, 1f, (y - baseHeight) / (height - baseHeight));
                    }

                    var world = new Vector3(foot.x, y, foot.z);
                    byte patch = Moss(world.x, y, world.z);
                    if (_region.SootSources != null)
                    {
                        float plume = soot * Mathf.Clamp01(1f - Mathf.Abs(y - fireHeight - 1f) / 5f);
                        patch = ToByte(.24f * (patch / 255f) + .76f * plume);
                    }
                    var color = new Color32(ToByte(openness), tint, patch, ToByte((height - y) / TopDepthRange));
                    _buffer.AddVertex(world - origin, normal, tangent, new Vector2(u, y), color);
                }
            }

            // Stitch each pair of neighbouring lines, always advancing on the side whose next
            // vertex is lower. With equal lines this gives ordinary quads.
            for (int line = 0; line < columns; line++)
            {
                float[] left = _lineLevels[line];
                float[] rightLevels = _lineLevels[line + 1];
                int leftLast = _lineCounts[line] - 1;
                int rightLast = _lineCounts[line + 1] - 1;
                int leftStart = _lineStarts[line];
                int rightStart = _lineStarts[line + 1];
                int i = 0;
                int j = 0;

                while (i < leftLast || j < rightLast)
                {
                    if (j == rightLast || (i < leftLast && left[i + 1] <= rightLevels[j + 1]))
                    {
                        _buffer.AddTriangle(leftStart + i, leftStart + i + 1, rightStart + j);
                        i++;
                    }
                    else
                    {
                        _buffer.AddTriangle(leftStart + i, rightStart + j + 1, rightStart + j);
                        j++;
                    }
                }
            }
        }

        // Inserts a height into a sorted line unless it lies outside the line or is there already.
        private static int InsertLevel(float[] levels, int count, float value)
        {
            if (value <= levels[0] + LevelEpsilon || value >= levels[count - 1] - LevelEpsilon)
            {
                return count;
            }

            int index = 1;
            while (levels[index] < value - LevelEpsilon)
            {
                index++;
            }

            if (Mathf.Abs(levels[index] - value) <= LevelEpsilon)
            {
                return count;
            }

            for (int i = count; i > index; i--)
            {
                levels[i] = levels[i - 1];
            }

            levels[index] = value;
            return count + 1;
        }

        // Openness at a point of the 2 m lattice: the mean over the floor tiles that touch it.
        // Ground vertices and wall bases use the same function, so they meet without a seam.
        private float SampleOpenness(float x, float z)
        {
            AxisTiles(Mathf.RoundToInt(x), out int ax, out int bx);
            AxisTiles(Mathf.RoundToInt(z), out int az, out int bz);

            // Around a gateway both regions that share it must agree, and each sees only its
            // own side: every lattice point that touches the gate tile takes the gate's value.
            if (IsGate(ax, az) || IsGate(bx, az) || IsGate(ax, bz) || IsGate(bx, bz))
            {
                return TileRasterizer.GateOpenness;
            }

            float sum = 0f;
            int count = 0;
            Accumulate(ax, az, ref sum, ref count);
            Accumulate(bx, az, ref sum, ref count);
            Accumulate(ax, bz, ref sum, ref count);
            Accumulate(bx, bz, ref sum, ref count);
            return count > 0 ? sum / count : 1f;
        }

        /// <summary>
        /// Share of the floor tiles touching a point of the 2 m lattice that lie in a chamber,
        /// 0..1: 1 inside a chamber, 0 in a corridor, 0.5 where a doorway meets the chamber.
        /// The ground shader paves corridors with slabs and chambers with cobbles by it.
        /// </summary>
        private float SampleChamber(float x, float z)
        {
            AxisTiles(Mathf.RoundToInt(x), out int ax, out int bx);
            AxisTiles(Mathf.RoundToInt(z), out int az, out int bz);

            float sum = 0f;
            int count = 0;
            AccumulateChamber(ax, az, ref sum, ref count);
            AccumulateChamber(bx, az, ref sum, ref count);
            AccumulateChamber(ax, bz, ref sum, ref count);
            AccumulateChamber(bx, bz, ref sum, ref count);
            return count > 0 ? sum / count : 0f;
        }

        private void AccumulateChamber(int tx, int ty, ref float sum, ref int count)
        {
            if (tx == int.MinValue || ty == int.MinValue || !_region.IsFloorTile(tx, ty))
            {
                return;
            }

            sum += _region.GetChamberIndexAtTile(tx, ty) >= 0 ? 1f : 0f;
            count++;
        }

        private void Accumulate(int tx, int ty, ref float sum, ref int count)
        {
            if (tx == int.MinValue || ty == int.MinValue || !_region.IsFloorTile(tx, ty))
            {
                return;
            }

            sum += _region.GetSkyOpenness(tx, ty);
            count++;
        }

        // Soil weight at a point of the 2 m lattice, see VegetationField.SoilWeight.
        private float Soil(float x, float z)
        {
            int xMetres = Mathf.RoundToInt(x);
            int zMetres = Mathf.RoundToInt(z);
            int column = xMetres / (int)MaxQuadSize - _soilCacheX;
            int row = zMetres / (int)MaxQuadSize - _soilCacheZ;
            if (column < 0 || row < 0 || column >= SoilCacheSide || row >= SoilCacheSide)
            {
                return _field.SoilWeight(xMetres, zMetres);
            }

            int index = row * SoilCacheSide + column;
            if (_soilCache[index] < 0f)
            {
                _soilCache[index] = _field.SoilWeight(xMetres, zMetres);
            }

            return _soilCache[index];
        }

        // Clearance of a point of the 2 m lattice from the walls: 0 when a wall tile touches it.
        // Every other lattice point is at least 2 m away from the nearest wall.
        private byte Clearance(float x, float z)
        {
            AxisTiles(Mathf.RoundToInt(x), out int ax, out int bx);
            AxisTiles(Mathf.RoundToInt(z), out int az, out int bz);
            bool touchesWall = IsWall(ax, az) || IsWall(bx, az) || IsWall(ax, bz) || IsWall(bx, bz);
            return touchesWall ? (byte)0 : (byte)255;
        }

        private bool IsGate(int tx, int ty)
        {
            return tx != int.MinValue && ty != int.MinValue && _region.IsBoundaryTile(tx, ty) && _region.IsFloorTile(tx, ty);
        }

        private bool IsWall(int tx, int ty)
        {
            return tx != int.MinValue && ty != int.MinValue && _region.IsWallTile(tx, ty);
        }

        // Tiles whose closed range contains a whole-metre coordinate: two on a tile boundary,
        // one in the middle of a 4 m strip (the second is then int.MinValue).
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

        private byte Tint(int tx, int ty)
        {
            return (byte)(MazeHash.Hash(_tintSeed, tx, ty) >> 24);
        }

        private byte Moss(float x, float y, float z)
        {
            return ToByte(MossNoise(_mossSeed, x + _noiseOffset.x, y, z + _noiseOffset.y));
        }

        /// <summary>Seed of the moss noise of a world; pass it to <see cref="MossNoise"/>.</summary>
        internal static int MossSeed(int worldSeed)
        {
            return MazeHash.Combine(worldSeed, MossSalt);
        }

        /// <summary>
        /// The low-frequency noise stored in the blue vertex channel, before it is clamped to
        /// 0..1, at an absolute position (region space plus <see cref="RegionData.AbsoluteOrigin"/>),
        /// so it runs on across region borders. The vegetation grows by the same noise as the
        /// moss the wall shader paints.
        /// </summary>
        internal static float MossNoise(int mossSeed, float x, float y, float z)
        {
            float noise = MazeHash.Fractal3(mossSeed, x * MossNoiseScale, y * MossNoiseScale, z * MossNoiseScale, 2);
            return (noise - 0.5f) * 1.6f + 0.5f;
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
        }
    }
}
