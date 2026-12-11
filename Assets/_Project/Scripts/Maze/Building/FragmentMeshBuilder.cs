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
    /// g = a random tint per tile, b = low-frequency world-space noise meant as a moss or
    /// wetness mask, a = 1.
    /// </para>
    /// </summary>
    public sealed class FragmentMeshBuilder
    {
        /// <summary>No quad is larger than this along either side, in metres.</summary>
        public const float MaxQuadSize = 2f;

        private const int TintSalt = 0x54494E54;
        private const int MossSalt = 0x4D4F5353;
        private const float MossNoiseScale = 1f / 11f;
        private const float StepFaceOpenness = 0.8f;

        private static readonly Vector4 s_tangentX = new Vector4(1f, 0f, 0f, -1f);

        private readonly RegionData _region;
        private readonly MeshBuffer _buffer = new MeshBuffer();
        private readonly float[] _levels = new float[64];
        private readonly int _tintSeed;
        private readonly int _mossSeed;

        public FragmentMeshBuilder(RegionData region)
        {
            _region = region ?? throw new System.ArgumentNullException(nameof(region));
            _tintSeed = MazeHash.Combine(region.Seed, TintSalt);
            _mossSeed = MazeHash.Combine(region.Seed, MossSalt);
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
            byte tint = Tint(tx, ty);

            int first = _buffer.VertexCount;
            for (int row = 0; row <= rows; row++)
            {
                for (int column = 0; column <= columns; column++)
                {
                    float x = x0 + column * stepX;
                    float z = z0 + row * stepZ;
                    var color = new Color32(ToByte(SampleOpenness(x, z)), tint, Moss(x, 0f, z), 255);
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
                    var color = new Color32(255, tint, Moss(x, height, z), 255);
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

            int columns = Mathf.CeilToInt(width / MaxQuadSize);
            float stepWidth = width / columns;

            // Rows break on a world grid of 2 m, so neighbouring faces line up.
            int levelCount = 0;
            _levels[levelCount++] = baseHeight;
            float next = (Mathf.Floor(baseHeight / MaxQuadSize) + 1f) * MaxQuadSize;
            while (next < height - 0.001f)
            {
                _levels[levelCount++] = next;
                next += MaxQuadSize;
            }

            _levels[levelCount++] = height;

            int first = _buffer.VertexCount;
            for (int level = 0; level < levelCount; level++)
            {
                float y = _levels[level];
                for (int column = 0; column <= columns; column++)
                {
                    Vector3 world = corner + right * (column * stepWidth);
                    world.y = y;

                    float openness;
                    if (outside)
                    {
                        openness = 1f;
                    }
                    else if (againstFloor)
                    {
                        openness = Mathf.Lerp(SampleOpenness(world.x, world.z), 1f, y / height);
                    }
                    else
                    {
                        openness = Mathf.Lerp(StepFaceOpenness, 1f, (y - baseHeight) / (height - baseHeight));
                    }

                    var uv = new Vector2(Vector3.Dot(world, right), y);
                    var color = new Color32(ToByte(openness), tint, Moss(world.x, y, world.z), 255);
                    _buffer.AddVertex(world - origin, normal, tangent, uv, color);
                }
            }

            _buffer.AddGridQuads(first, columns, levelCount - 1);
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

        private void Accumulate(int tx, int ty, ref float sum, ref int count)
        {
            if (tx == int.MinValue || ty == int.MinValue || !_region.IsFloorTile(tx, ty))
            {
                return;
            }

            sum += _region.GetSkyOpenness(tx, ty);
            count++;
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
            float noise = MazeHash.Fractal3(_mossSeed, x * MossNoiseScale, y * MossNoiseScale, z * MossNoiseScale, 2);
            return ToByte((noise - 0.5f) * 1.6f + 0.5f);
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
        }
    }
}
