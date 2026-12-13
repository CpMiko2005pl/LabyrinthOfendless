using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Building
{
    // One visual cap per fragment. Heights used by navigation, physics and dressing stay intact.
    internal sealed class WallCrownBuilder
    {
        private readonly RegionData _region;
        private readonly int _seed;
        private readonly HashSet<Vector2Int> _reserved;
        private readonly Vector3[] _foot = new Vector3[5];
        private readonly Vector3[] _rim = new Vector3[5];
        private readonly Vector3[] _cap = new Vector3[5];

        internal WallCrownBuilder(RegionData region, IReadOnlyList<PropPlacement> props)
        {
            _region = region;
            _seed = MazeHash.Combine(region.Seed, 0x43524F57);
            if (region.Land != LandKind.HunterQuarter || props == null) return;

            // CatwalkPlanner grows at most five more slabs along the same unbroken line.
            // Reserve both possible directions before the asynchronous plan is available.
            _reserved = new HashSet<Vector2Int>();
            for (int i = 0; i < props.Count; i++)
            {
                PropPlacement p = props[i];
                if (p.Kind != PropKind.HunterWalk && p.Kind != PropKind.HunterBend && p.Kind != PropKind.HunterBreak) continue;
                Vector3 along = p.Rotation * Vector3.right;
                var step = Mathf.Abs(along.x) > .5f ? Vector2Int.right : Vector2Int.up;
                var tile = new Vector2Int(MazeMetrics.WorldToTile(p.Position.x), MazeMetrics.WorldToTile(p.Position.z));
                _reserved.Add(tile);
                Reserve(tile, step);
                Reserve(tile, -step);
            }
        }

        private void Reserve(Vector2Int tile, Vector2Int step)
        {
            for (int i = 0; i < 11; i++)
            {
                tile += step;
                if (tile.x < 0 || tile.y < 0 || tile.x >= _region.TilesX || tile.y >= _region.TilesY ||
                    !_region.IsWallTile(tile.x, tile.y)) break;
                _reserved.Add(tile);
            }
        }

        internal void Fill(int fx, int fy, MeshBuffer buffer)
        {
            buffer.Clear();
            if (_region.Land == LandKind.HunterQuarter && _reserved == null) return;
            RectInt range = _region.GetFragmentTileRange(fx, fy);
            Vector3 origin = _region.GetFragmentOrigin(fx, fy);
            for (int z = range.yMin; z < range.yMax && z < _region.TilesY - 1; z++)
            for (int x = range.xMin; x < range.xMax && x < _region.TilesX - 1; x++)
            {
                bool arch = (x == 0 || z == 0) && _region.IsGateTile(x, z);
                if (!arch && !_region.IsWallTile(x, z)) continue;
                if (_reserved != null && _reserved.Contains(new Vector2Int(x, z))) continue;
                float height = arch ? _region.Settings.BoundaryWallHeight : _region.GetWallHeight(x, z);
                if (height <= 0f) continue;
                bool alongX = !MazeMetrics.IsWallStrip(x);
                Vector3 axis = alongX ? Vector3.right : Vector3.forward;
                Vector3 across = Vector3.Cross(Vector3.up, axis);
                Vector3 centre = new Vector3(MazeMetrics.TileCenter(x), height, MazeMetrics.TileCenter(z)) - origin;
                float length = MazeMetrics.TileSize(alongX ? x : z);
                int count = length > 2f ? 2 : 1;
                float start = -.5f * length;
                for (int i = 0; i < count; i++)
                {
                    uint bits = MazeHash.Hash(_seed, x, z, i);
                    float end = i == count - 1 ? .5f * length : length * ((i + 1f) / count - .5f) + ((bits & 15) - 7f) * .033f;
                    if ((bits & 0x30) != 0)
                    {
                        float depth = 1.99f - ((bits >> 6) & 7) * .095f;
                        float inset = (2f - depth) * ((bits & 512) == 0 ? -.45f : .45f);
                        Vector3 middle = centre + axis * ((start + end) * .5f) + across * inset;
                        Block(buffer, middle, axis * ((end - start) * .5f - .016f), across * (.5f * depth), bits);
                    }
                    start = end;
                }
            }
        }

        // Clockwise from above. The fifth edge cuts away a corner; each shoulder falls
        // independently. Keep the bed below the original top so no daylight leaks through.
        private void Block(MeshBuffer mesh, Vector3 c, Vector3 a, Vector3 b, uint bits)
        {
            if ((bits & 1024) != 0) { a = -a; b = -b; }
            float chip = .12f + ((bits >> 11) & 7) * .1f;
            _foot[0] = c - a - b;
            _foot[1] = c + a - b;
            _foot[2] = c + a + b * (1f - chip);
            _foot[3] = c + b + a * (1f - chip * .8f);
            _foot[4] = c - a + b;
            float rise = .18f + ((bits >> 14) & 15) * .025f;
            byte patch = (byte)(bits >> 24);
            for (int i = 0; i < 5; i++)
            {
                float wear = ((bits >> (18 + i * 2)) & 3) * .041f;
                _rim[i] = _foot[i] + Vector3.up * (rise - wear);
                _cap[i] = Vector3.Lerp(_rim[i], c + Vector3.up * rise, .08f + wear) + Vector3.up * .072f;
                _foot[i].y -= .025f;
            }
            for (int i = 0; i < 5; i++)
            {
                int j = (i + 1) % 5;
                Vector3 tangent = (_foot[j] - _foot[i]).normalized;
                Vector3 normal = Vector3.Cross(tangent, Vector3.up);
                Quad(mesh, _foot[i], _foot[j], _rim[j], _rim[i], normal, tangent, patch, 115);
                Quad(mesh, _rim[i], _rim[j], _cap[j], _cap[i], (normal + Vector3.up).normalized, tangent, patch, 226);
            }
            int first = mesh.VertexCount;
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = _cap[i];
                mesh.AddVertex(p, Vector3.up, new Vector4(1, 0, 0, -1), new Vector2(p.x, p.z), new Color32(255, 128, patch, 0));
            }
            for (int i = 1; i < 4; i++) mesh.AddTriangle(first, first + i, first + i + 1);
        }

        private static void Quad(MeshBuffer mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector3 n, Vector3 t, byte patch, byte shade)
        {
            Vector4 tangent = new Vector4(t.x, t.y, t.z, 1);
            Vector3 up = Vector3.Cross(n, t);
            var low = new Color32(shade, 128, patch, 0);
            var high = new Color32(255, 128, patch, 0);
            int k = mesh.AddVertex(a, n, tangent, new Vector2(Vector3.Dot(t, a), Vector3.Dot(up, a)), low);
            mesh.AddVertex(b, n, tangent, new Vector2(Vector3.Dot(t, b), Vector3.Dot(up, b)), low);
            mesh.AddVertex(c, n, tangent, new Vector2(Vector3.Dot(t, c), Vector3.Dot(up, c)), high);
            mesh.AddVertex(d, n, tangent, new Vector2(Vector3.Dot(t, d), Vector3.Dot(up, d)), high);
            mesh.AddTriangle(k, k + 1, k + 2);
            mesh.AddTriangle(k, k + 2, k + 3);
        }
    }
}
