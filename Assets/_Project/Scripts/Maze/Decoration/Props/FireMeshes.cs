using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The two meshes every fire pit shares: the flame billboards (Labyrinth/Fire, mode 0)
    /// and the burnt logs that lie in the pit.
    /// </summary>
    public static class FireMeshes
    {
        // Each flame: centre, width, height, seed. All rise from the logs.
        private static readonly (Vector3 centre, float width, float height, float seed)[] s_flames =
        {
            (new Vector3(0f, 0.1f, 0f), 0.62f, 0.85f, 0.0f),
            (new Vector3(0.1f, 0.1f, 0.06f), 0.42f, 0.62f, 1.7f),
            (new Vector3(-0.09f, 0.1f, -0.07f), 0.4f, 0.58f, 3.1f),
            (new Vector3(0.02f, 0.1f, 0.09f), 0.3f, 0.95f, 5.3f),
        };

        /// <summary>Flame billboards: four vertices per flame at its centre; TEXCOORD1 holds the corner offset and the seed.</summary>
        public static Mesh BuildFlames()
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var corners = new List<Vector4>();
            var indices = new List<int>();
            foreach ((Vector3 centre, float width, float height, float seed) in s_flames)
            {
                int start = vertices.Count;
                for (int i = 0; i < 4; i++)
                {
                    float u = (i == 1 || i == 2) ? 1f : 0f;
                    float v = i >= 2 ? 1f : 0f;
                    vertices.Add(centre);
                    uvs.Add(new Vector2(u, v));
                    corners.Add(new Vector4((u - 0.5f) * width, v * height, seed, 0f));
                }

                indices.Add(start);
                indices.Add(start + 3);
                indices.Add(start + 2);
                indices.Add(start);
                indices.Add(start + 2);
                indices.Add(start + 1);
            }

            var mesh = new Mesh { name = "Fire Flames" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, corners);
            mesh.SetTriangles(indices, 0, false);

            // The vertices sit at the centres; the billboards reach this far around them.
            mesh.bounds = new Bounds(new Vector3(0f, 0.6f, 0f), new Vector3(1.2f, 1.3f, 1.2f));
            return mesh;
        }

        /// <summary>Four burnt logs lying in a star, their inner ends raised on each other.</summary>
        public static Mesh BuildLogs()
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var indices = new List<int>();
            const int Sides = 7;

            for (int log = 0; log < 4; log++)
            {
                float angle = log * 90f + (log % 2) * 18f + 10f;
                Vector3 outward = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                Vector3 inner = outward * 0.06f + Vector3.up * (0.16f + 0.03f * log);
                Vector3 outer = outward * 0.52f + Vector3.up * 0.07f;
                float radius = 0.05f + 0.01f * (log % 2);
                Vector3 axis = (outer - inner).normalized;
                Vector3 side = Vector3.Cross(axis, Vector3.up).normalized;
                Vector3 up = Vector3.Cross(side, axis);
                int start = vertices.Count;

                for (int end = 0; end < 2; end++)
                {
                    Vector3 centre = end == 0 ? inner : outer;
                    for (int s = 0; s <= Sides; s++)
                    {
                        float a = s / (float)Sides * Mathf.PI * 2f;
                        Vector3 normal = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                        vertices.Add(centre + normal * radius);
                        normals.Add(normal);
                        uvs.Add(new Vector2(0.1f + 0.15f * s / Sides + 0.2f * log, 0.1f + 0.3f * end));
                    }
                }

                for (int s = 0; s < Sides; s++)
                {
                    int a = start + s;
                    int b = start + Sides + 1 + s;
                    indices.Add(a);
                    indices.Add(b);
                    indices.Add(a + 1);
                    indices.Add(a + 1);
                    indices.Add(b);
                    indices.Add(b + 1);
                }

                // The outer end is capped; the inner ends hide in each other.
                int cap = vertices.Count;
                vertices.Add(outer);
                normals.Add(axis);
                uvs.Add(new Vector2(0.5f, 0.5f));
                for (int s = 0; s < Sides; s++)
                {
                    indices.Add(cap);
                    indices.Add(start + Sides + 1 + s + 1);
                    indices.Add(start + Sides + 1 + s);
                }
            }

            var mesh = new Mesh { name = "Fire Logs" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0, true);
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
