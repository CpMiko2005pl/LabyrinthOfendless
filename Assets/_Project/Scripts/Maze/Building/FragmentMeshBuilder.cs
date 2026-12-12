using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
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
    /// are part of the ground mesh, so the collider and the NavMesh follow them.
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
        private const float GateFrameHeight = 2.5f;
        private const float OutsideBaseOpenness = 0.25f;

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

        public FragmentMeshBuilder(RegionData region)
        {
            _region = region ?? throw new System.ArgumentNullException(nameof(region));
            _field = new VegetationField(region, VegetationSettings.Default);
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
            FillWalls(fragmentX, fragmentY, data.Walls);
            FillGround(fragmentX, fragmentY, data.Ground);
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

        // A gatehouse: two piers flanking the opening and a lintel block across it, all proud
        // of the wall on both faces, and above them the wall itself carried over the opening.
        private void AddGateway(float a0, float a1, bool alongX, byte tint, Vector3 origin)
        {
            RegionSettings settings = _region.Settings;
            float wallTop = settings.BoundaryWallHeight;
            float opening = Mathf.Min(settings.GateWallHeight, wallTop - 1f);
            float frameTop = Mathf.Min(opening + GateFrameHeight, wallTop);
            float near = -GatePierDepth;
            float far = MazeMetrics.WallThickness + GatePierDepth;
            float inner = MazeMetrics.WallThickness;
            float dark = TileRasterizer.GateOpenness;

            // Piers: the parts that stand proud of the wall, on both faces.
            const int pier = FaceEast | FaceWest | FaceTop;
            AddStripBox(a0 - GatePierWidth, a0, near, 0f, 0f, frameTop, alongX, pier | FaceSouth, frameTop, dark, tint, origin);
            AddStripBox(a0 - GatePierWidth, a0, inner, far, 0f, frameTop, alongX, pier | FaceNorth, frameTop, dark, tint, origin);
            AddStripBox(a1, a1 + GatePierWidth, near, 0f, 0f, frameTop, alongX, pier | FaceSouth, frameTop, dark, tint, origin);
            AddStripBox(a1, a1 + GatePierWidth, inner, far, 0f, frameTop, alongX, pier | FaceNorth, frameTop, dark, tint, origin);

            // The lintel block: its soffit runs through the whole passage.
            if (frameTop > opening)
            {
                AddStripBox(a0, a1, near, 0f, opening, frameTop, alongX, FaceSouth | FaceTop | FaceBottom, frameTop, dark, tint, origin);
                AddStripBox(a0, a1, 0f, inner, opening, frameTop, alongX, FaceBottom, frameTop, dark, tint, origin);
                AddStripBox(a0, a1, inner, far, opening, frameTop, alongX, FaceNorth | FaceTop | FaceBottom, frameTop, dark, tint, origin);
            }

            // The wall above the gatehouse.
            if (wallTop > frameTop)
            {
                AddStripBox(a0, a1, 0f, inner, frameTop, wallTop, alongX, FaceSouth | FaceNorth | FaceTop, wallTop, 1f, tint, origin);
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
                    _buffer.AddVertex(new Vector3(x - origin.x, 0f, z - origin.z), Vector3.up, s_tangentX, new Vector2(x, z), color,
                        new Vector2(Soil(x, z), 0f));
                }
            }

            _buffer.AddGridQuads(first, columns, rows);
        }

        // One 2 m cell of ordinary floor with its own four vertices.
        private void AddGroundCell(float x0, float z0, Vector3 origin)
        {
            int first = _buffer.VertexCount;
            for (int i = 0; i < 4; i++)
            {
                float x = x0 + (i & 1) * MaxQuadSize;
                float z = z0 + (i >> 1) * MaxQuadSize;
                var color = new Color32(ToByte(SampleOpenness(x, z)), ToByte(SampleChamber(x, z)), Moss(x, 0f, z), Clearance(x, z));
                _buffer.AddVertex(new Vector3(x - origin.x, 0f, z - origin.z), Vector3.up, s_tangentX, new Vector2(x, z), color,
                    new Vector2(Soil(x, z), 0f));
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
                    var color = new Color32(ToByte(openness), tint, Moss(world.x, y, world.z), ToByte((height - y) / TopDepthRange));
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
