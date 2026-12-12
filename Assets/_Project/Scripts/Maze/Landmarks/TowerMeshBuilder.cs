using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Landmarks
{
    /// <summary>
    /// Builds the mesh of a tower: a square shaft of the same stone as the walls with a band
    /// halfway up and either a crown with battlements or a broken top. The vertex colours
    /// follow the rules of the wall faces (see FragmentMeshBuilder), so the wall material
    /// draws it. A whole tower is a few hundred triangles, cheap enough to show from afar.
    /// The mesh is in the tower's own space: its origin is the middle of its foot.
    /// </summary>
    public sealed class TowerMeshBuilder
    {
        private const float RowHeight = 4f;
        private const float CrownOverhang = 0.45f;
        private const float CrownHeight = 1.7f;
        private const float MerlonHeight = 1f;
        private const float MerlonSize = 1f;

        private readonly MeshBuffer _buffer = new MeshBuffer();
        private int _mossSeed;
        private Vector3 _absolute;
        private float _top;
        private float _wallHeight;
        private byte _tint;

        public int TriangleCount => _buffer.TriangleCount;

        /// <summary>
        /// Builds a tower into a mesh, replacing what it held. <paramref name="absolutePosition"/>
        /// is its foot in absolute coordinates (region space plus the region's absolute origin):
        /// the moss noise of the walls runs on over the tower.
        /// </summary>
        public void BuildInto(Mesh mesh, in Landmark tower, int worldSeed, Vector3 absolutePosition)
        {
            _buffer.Clear();
            _mossSeed = FragmentMeshBuilder.MossSeed(worldSeed);
            _absolute = absolutePosition;
            _top = tower.Height;
            _wallHeight = Mathf.Max(1f, tower.BaseHeight);
            _tint = (byte)(tower.Seed >> 24);
            var rng = new MazeRandom(unchecked((int)tower.Seed), 0x544F5752);

            float half = tower.Width * 0.5f;
            if (tower.Kind == LandmarkKind.BrokenTower)
            {
                BuildBroken(half, ref rng);
            }
            else
            {
                BuildWhole(half);
            }

            // The band sits where the tower clears the walls around it.
            float bandY = Mathf.Min(tower.BaseHeight + 2.5f, _top - 6f);
            AddBox(new Vector3(-half - 0.14f, bandY, -half - 0.14f), new Vector3(half + 0.14f, bandY + 0.45f, half + 0.14f), true, true);

            _buffer.ApplyTo(mesh);
            mesh.RecalculateBounds();
        }

        private void BuildWhole(float half)
        {
            float crownTop = _top - MerlonHeight;
            float crownBottom = crownTop - CrownHeight;
            AddBox(new Vector3(-half, 0f, -half), new Vector3(half, crownBottom, half), false, false);

            float outer = half + CrownOverhang;
            AddBox(new Vector3(-outer, crownBottom, -outer), new Vector3(outer, crownTop, outer), true, true);
            for (int i = 0; i < 4; i++)
            {
                float x = (i & 1) == 0 ? -outer : outer - MerlonSize;
                float z = (i & 2) == 0 ? -outer : outer - MerlonSize;
                AddBox(new Vector3(x, crownTop, z), new Vector3(x + MerlonSize, _top, z + MerlonSize), true, false);
            }
        }

        // The top has come down: the four quarters of the shaft end at different heights.
        private void BuildBroken(float half, ref MazeRandom rng)
        {
            float breakHeight = _top - Mathf.Lerp(4f, 7f, rng.NextFloat());
            AddBox(new Vector3(-half, 0f, -half), new Vector3(half, breakHeight, half), true, false);

            int tallest = rng.Range(0, 4);
            int gone = (tallest + 2 + rng.Range(0, 2)) % 4;
            for (int i = 0; i < 4; i++)
            {
                if (i == gone)
                {
                    continue;
                }

                float height = i == tallest ? _top : Mathf.Lerp(breakHeight + 0.8f, _top - 1.2f, rng.NextFloat());
                float x = (i & 1) == 0 ? -half : 0f;
                float z = (i & 2) == 0 ? -half : 0f;
                AddBox(new Vector3(x, breakHeight, z), new Vector3(x + half, height, z + half), true, false);
            }
        }

        private void AddBox(Vector3 min, Vector3 max, bool top, bool bottom)
        {
            Vector3 size = max - min;
            AddFace(new Vector3(max.x, min.y, max.z), Vector3.left, size.x, Vector3.up, size.y, Vector3.forward);
            AddFace(new Vector3(min.x, min.y, min.z), Vector3.right, size.x, Vector3.up, size.y, Vector3.back);
            AddFace(new Vector3(max.x, min.y, min.z), Vector3.forward, size.z, Vector3.up, size.y, Vector3.right);
            AddFace(new Vector3(min.x, min.y, max.z), Vector3.back, size.z, Vector3.up, size.y, Vector3.left);
            if (top)
            {
                AddFace(new Vector3(min.x, max.y, min.z), Vector3.right, size.x, Vector3.forward, size.z, Vector3.up);
            }

            if (bottom)
            {
                AddFace(new Vector3(min.x, min.y, max.z), Vector3.right, size.x, Vector3.back, size.z, Vector3.down);
            }
        }

        private void AddFace(Vector3 corner, Vector3 right, float width, Vector3 up, float height, Vector3 normal)
        {
            if (width <= 0f || height <= 0f)
            {
                return;
            }

            bool vertical = Mathf.Abs(normal.y) < 0.5f;
            int rows = vertical ? Mathf.Max(1, Mathf.CeilToInt(height / RowHeight - 0.001f)) : 1;
            float step = height / rows;
            var tangent = new Vector4(right.x, right.y, right.z, -1f);

            int first = _buffer.VertexCount;
            for (int row = 0; row <= rows; row++)
            {
                for (int column = 0; column <= 1; column++)
                {
                    Vector3 position = corner + right * (column * width) + up * (row * step);

                    // Between the walls the stone is as shaded as theirs; above them it stands in the open.
                    float openness = normal.y < -0.5f ? 0.55f : Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(position.y / _wallHeight));
                    float depth = normal.y > 0.5f ? 0f : (_top - position.y) / FragmentMeshBuilder.TopDepthRange;
                    float moss = FragmentMeshBuilder.MossNoise(_mossSeed, _absolute.x + position.x, position.y, _absolute.z + position.z);
                    var color = new Color32(ToByte(openness), _tint, ToByte(moss), ToByte(depth));
                    Vector2 uv = vertical ? new Vector2(Vector3.Dot(position, right), position.y) : new Vector2(position.x, position.z);
                    _buffer.AddVertex(position, normal, tangent, uv, color);
                }
            }

            _buffer.AddGridQuads(first, 1, rows);
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
        }
    }
}
