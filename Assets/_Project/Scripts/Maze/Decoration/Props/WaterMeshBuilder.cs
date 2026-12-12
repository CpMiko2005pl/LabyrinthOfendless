using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The surface of a pool: a flat grid at <see cref="WaterPool.SurfaceHeight"/> over the
    /// pool's shape, with the shore fade in the vertex alpha and the sky openness of the
    /// ground in red (see Labyrinth/Water). Cells entirely on dry ground are left out.
    /// </summary>
    public static class WaterMeshBuilder
    {
        /// <summary>Grid spacing, metres.</summary>
        public const float Cell = 0.5f;

        /// <summary>Distance from the shore over which the water fades in, metres.</summary>
        public const float ShoreFade = 1.2f;

        // Scratch buffers, kept between calls so that a pool streaming in leaves no garbage.
        // Pools are built on the main thread only.
        private static readonly List<Vector3> s_vertices = new List<Vector3>(4096);
        private static readonly List<Vector3> s_normals = new List<Vector3>(4096);
        private static readonly List<Color32> s_colors = new List<Color32>(4096);
        private static readonly List<int> s_indices = new List<int>(16384);
        private static float[] s_depth = new float[4096];
        private static int[] s_map = new int[4096];

        /// <summary>
        /// Builds the surface of a pool. With <paramref name="mesh"/> given, its content is
        /// replaced and it is returned; otherwise a new mesh is made.
        /// </summary>
        public static Mesh Build(WaterPool pool, VegetationField field, Vector3 origin, Mesh mesh = null)
        {
            Vector2 min = pool.Min - new Vector2(WaterPool.ShoreWander + Cell, WaterPool.ShoreWander + Cell);
            Vector2 max = pool.Max + new Vector2(WaterPool.ShoreWander + Cell, WaterPool.ShoreWander + Cell);
            int columns = Mathf.CeilToInt((max.x - min.x) / Cell);
            int rows = Mathf.CeilToInt((max.y - min.y) / Cell);

            int points = (columns + 1) * (rows + 1);
            if (s_depth.Length < points)
            {
                int size = Mathf.NextPowerOfTwo(points);
                s_depth = new float[size];
                s_map = new int[size];
            }

            float[] depth = s_depth;
            for (int z = 0; z <= rows; z++)
            {
                for (int x = 0; x <= columns; x++)
                {
                    depth[z * (columns + 1) + x] = pool.ShoreDistance(min + new Vector2(x * Cell, z * Cell));
                }
            }

            List<Vector3> vertices = s_vertices;
            List<Color32> colors = s_colors;
            List<int> indices = s_indices;
            vertices.Clear();
            colors.Clear();
            indices.Clear();
            int[] map = s_map;
            for (int i = 0; i < points; i++)
            {
                map[i] = -1;
            }

            for (int z = 0; z < rows; z++)
            {
                for (int x = 0; x < columns; x++)
                {
                    int a = z * (columns + 1) + x;
                    int b = a + 1;
                    int c = a + columns + 1;
                    int d = c + 1;
                    if (depth[a] <= 0f && depth[b] <= 0f && depth[c] <= 0f && depth[d] <= 0f)
                    {
                        continue;
                    }

                    int va = Vertex(a, x, z);
                    int vb = Vertex(b, x + 1, z);
                    int vc = Vertex(c, x, z + 1);
                    int vd = Vertex(d, x + 1, z + 1);
                    indices.Add(va);
                    indices.Add(vc);
                    indices.Add(vb);
                    indices.Add(vb);
                    indices.Add(vc);
                    indices.Add(vd);
                }
            }

            int Vertex(int index, int x, int z)
            {
                if (map[index] >= 0)
                {
                    return map[index];
                }

                Vector2 point = min + new Vector2(x * Cell, z * Cell);
                float fade = Mathf.Clamp01(depth[index] / ShoreFade);
                fade = fade * fade * (3f - 2f * fade);
                float openness = field.GroundOpenness(point.x, point.y);
                map[index] = vertices.Count;
                vertices.Add(new Vector3(point.x, WaterPool.SurfaceHeight, point.y) - origin);
                colors.Add(new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(openness) * 255f), 0, 0, (byte)Mathf.RoundToInt(fade * 255f)));
                return map[index];
            }

            if (mesh == null)
            {
                mesh = new Mesh { name = "Water" };
            }
            else
            {
                mesh.Clear();
            }

            mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            s_normals.Clear();
            for (int i = 0; i < vertices.Count; i++)
            {
                s_normals.Add(Vector3.up);
            }

            mesh.SetNormals(s_normals);
            mesh.SetTriangles(indices, 0, true);
            return mesh;
        }
    }
}
