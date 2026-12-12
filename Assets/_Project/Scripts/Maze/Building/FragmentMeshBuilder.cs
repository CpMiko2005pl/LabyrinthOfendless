using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Building
{
    /// <summary>
    /// Turns the tiles of one fragment into two meshes: the walls and the ground.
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

        private static readonly Vector4 s_tangentX = new Vector4(1f, 0f, 0f, -1f);

        private readonly RegionData _region;
        private readonly MeshBuffer _buffer = new MeshBuffer();
        private readonly float[][] _lineLevels = new float[MaxLines][];
        private readonly int[] _lineCounts = new int[MaxLines];
        private readonly int[] _lineStarts = new int[MaxLines];
        private readonly int _tintSeed;
        private readonly int _mossSeed;

        public FragmentMeshBuilder(RegionData region)
        {
            _region = region ?? throw new System.ArgumentNullException(nameof(region));
            _tintSeed = MazeHash.Combine(region.Seed, TintSalt);
            _mossSeed = MazeHash.Combine(region.Seed, MossSalt);
            for (int i = 0; i < MaxLines; i++)
            {
                _lineLevels[i] = new float[MaxLevels];
            }
        }

        /// <summary>
        /// Whether boundary walls get faces on the side that looks out of the region. Useful
        /// while there is a single region; neighbours will hide those faces later.
        /// </summary>
        public bool BuildOuterBoundaryFaces { get; set; } = true;

        /// <summary>Builds the wall mesh of a fragment, or returns null when it has no walls.</summary>
        public Mesh BuildWalls(int fragmentX, int fragmentY)
        {
            _buffer.Clear();
            RectInt tiles = _region.GetFragmentTileRange(fragmentX, fragmentY);
            Vector3 origin = _region.GetFragmentOrigin(fragmentX, fragmentY);

            for (int ty = tiles.yMin; ty < tiles.yMax; ty++)
            {
                for (int tx = tiles.xMin; tx < tiles.xMax; tx++)
                {
                    if (_region.IsWallTile(tx, ty))
                    {
                        AddWallTile(tx, ty, origin);
                    }
                }
            }

            return _buffer.ToMesh($"Walls {fragmentX},{fragmentY}");
        }

        /// <summary>Builds the ground mesh of a fragment, or returns null when it has no floor.</summary>
        public Mesh BuildGround(int fragmentX, int fragmentY)
        {
            _buffer.Clear();
            RectInt tiles = _region.GetFragmentTileRange(fragmentX, fragmentY);
            Vector3 origin = _region.GetFragmentOrigin(fragmentX, fragmentY);

            for (int ty = tiles.yMin; ty < tiles.yMax; ty++)
            {
                for (int tx = tiles.xMin; tx < tiles.xMax; tx++)
                {
                    if (_region.IsFloorTile(tx, ty))
                    {
                        AddGroundTile(tx, ty, origin);
                    }
                }
            }

            return _buffer.ToMesh($"Ground {fragmentX},{fragmentY}");
        }

        private void AddGroundTile(int tx, int ty, Vector3 origin)
        {
            float x0 = MazeMetrics.TileMin(tx);
            float z0 = MazeMetrics.TileMin(ty);
            int columns = Mathf.CeilToInt(MazeMetrics.TileSize(tx) / MaxQuadSize);
            int rows = Mathf.CeilToInt(MazeMetrics.TileSize(ty) / MaxQuadSize);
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
                    _buffer.AddVertex(new Vector3(x - origin.x, 0f, z - origin.z), Vector3.up, s_tangentX, new Vector2(x, z), color);
                }
            }

            _buffer.AddGridQuads(first, columns, rows);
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

        // Clearance of a point of the 2 m lattice from the walls: 0 when a wall tile touches it.
        // Every other lattice point is at least 2 m away from the nearest wall.
        private byte Clearance(float x, float z)
        {
            AxisTiles(Mathf.RoundToInt(x), out int ax, out int bx);
            AxisTiles(Mathf.RoundToInt(z), out int az, out int bz);
            bool touchesWall = IsWall(ax, az) || IsWall(bx, az) || IsWall(ax, bz) || IsWall(bx, bz);
            return touchesWall ? (byte)0 : (byte)255;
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
            return ToByte(MossNoise(_mossSeed, x, y, z));
        }

        /// <summary>Seed of the moss noise of a region; pass it to <see cref="MossNoise"/>.</summary>
        internal static int MossSeed(int regionSeed)
        {
            return MazeHash.Combine(regionSeed, MossSalt);
        }

        /// <summary>
        /// The low-frequency noise stored in the blue vertex channel, before it is clamped to
        /// 0..1, at a position in region space. The vegetation grows by the same noise as the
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
