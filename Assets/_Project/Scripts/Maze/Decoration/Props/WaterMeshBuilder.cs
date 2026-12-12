using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The surface of the water in a basin: a flat grid at <see cref="WaterPool.SurfaceHeight"/>
    /// from one riser of the coping to the other (<see cref="WaterPool.WaterMin"/> ..
    /// <see cref="WaterPool.WaterMax"/>), with the sky openness of the ground in the red vertex
    /// channel and alpha 1 (see Labyrinth/Water, which works the depth out for itself).
    /// </summary>
    public static class WaterMeshBuilder
    {
        /// <summary>Largest grid spacing, metres.</summary>
        public const float Cell = 2f;

        // Scratch buffers, kept between calls so that a pool streaming in leaves no garbage.
        // Pools are built on the main thread only.
        private static readonly List<Vector3> s_vertices = new List<Vector3>(512);
        private static readonly List<Vector3> s_normals = new List<Vector3>(512);
        private static readonly List<Color32> s_colors = new List<Color32>(512);
        private static readonly List<int> s_indices = new List<int>(2048);

        /// <summary>
        /// Builds the surface of a pool. With <paramref name="mesh"/> given, its content is
        /// replaced and it is returned; otherwise a new mesh is made.
        /// </summary>
        public static Mesh Build(WaterPool pool, VegetationField field, Vector3 origin, Mesh mesh = null)
        {
            Vector2 min = pool.WaterMin;
            Vector2 max = pool.WaterMax;
            int columns = Mathf.Max(1, Mathf.CeilToInt((max.x - min.x) / Cell - 0.001f));
            int rows = Mathf.Max(1, Mathf.CeilToInt((max.y - min.y) / Cell - 0.001f));
            float stepX = (max.x - min.x) / columns;
            float stepZ = (max.y - min.y) / rows;

            List<Vector3> vertices = s_vertices;
            List<Vector3> normals = s_normals;
            List<Color32> colors = s_colors;
            List<int> indices = s_indices;
            vertices.Clear();
            normals.Clear();
            colors.Clear();
            indices.Clear();

            for (int z = 0; z <= rows; z++)
            {
                for (int x = 0; x <= columns; x++)
                {
                    var point = new Vector2(min.x + x * stepX, min.y + z * stepZ);
                    float openness = field.GroundOpenness(point.x, point.y);
                    vertices.Add(new Vector3(point.x, WaterPool.SurfaceHeight, point.y) - origin);
                    normals.Add(Vector3.up);
                    colors.Add(new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(openness) * 255f), 0, 0, 255));
                }
            }

            int stride = columns + 1;
            for (int z = 0; z < rows; z++)
            {
                for (int x = 0; x < columns; x++)
                {
                    int a = z * stride + x;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    indices.Add(a);
                    indices.Add(c);
                    indices.Add(b);
                    indices.Add(b);
                    indices.Add(c);
                    indices.Add(d);
                }
            }

            if (mesh == null)
            {
                mesh = new Mesh { name = "Water" };
            }
            else
            {
                mesh.Clear();
            }

            mesh.indexFormat = IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices, 0, true);
            return mesh;
        }
    }
}
