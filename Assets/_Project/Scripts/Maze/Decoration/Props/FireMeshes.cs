using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The meshes the fires share: the flame billboards of each <see cref="FireStyle"/>
    /// (Labyrinth/Fire, mode 0) and the burnt logs that lie in a pit or a brazier.
    /// </summary>
    public static class FireMeshes
    {
        // Each flame: centre, width, height, seed. All rise from the logs, the wrapped head or the wick.
        private static readonly (Vector3 centre, float width, float height, float seed)[] s_pitFlames =
        {
            (new Vector3(0f, 0.1f, 0f), 0.62f, 0.85f, 0.0f),
            (new Vector3(0.1f, 0.1f, 0.06f), 0.42f, 0.62f, 1.7f),
            (new Vector3(-0.09f, 0.1f, -0.07f), 0.4f, 0.58f, 3.1f),
            (new Vector3(0.02f, 0.1f, 0.09f), 0.3f, 0.95f, 5.3f),
        };

        private static readonly (Vector3 centre, float width, float height, float seed)[] s_brazierFlames =
        {
            (new Vector3(0f, 0.06f, 0f), 0.44f, 0.66f, 0.6f),
            (new Vector3(0.07f, 0.06f, 0.04f), 0.3f, 0.5f, 2.3f),
            (new Vector3(-0.06f, 0.06f, -0.05f), 0.28f, 0.56f, 4.1f),
        };

        // The head is about 7 cm thick; the tongues start low on it, so they wrap round it.
        private static readonly (Vector3 centre, float width, float height, float seed)[] s_torchFlames =
        {
            (new Vector3(0f, -0.05f, 0f), 0.17f, 0.36f, 0.9f),
            (new Vector3(0.012f, -0.03f, 0.01f), 0.12f, 0.27f, 2.9f),
            (new Vector3(-0.01f, -0.04f, -0.012f), 0.11f, 0.31f, 4.7f),
        };

        private static readonly (Vector3 centre, float width, float height, float seed)[] s_lampFlames =
        {
            (new Vector3(0f, -0.01f, 0f), 0.035f, 0.075f, 1.3f),
        };

        /// <summary>The pit's flame billboards.</summary>
        public static Mesh BuildFlames()
        {
            return BuildFlames(FireStyle.Pit);
        }

        /// <summary>Flame billboards of a style: four vertices per flame at its centre; TEXCOORD1 holds the corner offset and the seed.</summary>
        public static Mesh BuildFlames(FireStyle style)
        {
            (Vector3 centre, float width, float height, float seed)[] flames =
                style == FireStyle.Brazier ? s_brazierFlames : style == FireStyle.Torch ? s_torchFlames : style == FireStyle.Lamp ? s_lampFlames : s_pitFlames;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var corners = new List<Vector4>();
            var indices = new List<int>();
            float reach = 0f;
            float top = 0f;
            foreach ((Vector3 centre, float width, float height, float seed) in flames)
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
                reach = Mathf.Max(reach, new Vector2(centre.x, centre.z).magnitude + width * 0.5f);
                top = Mathf.Max(top, centre.y + height);
            }

            var mesh = new Mesh { name = "Fire Flames " + style };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, corners);
            mesh.SetTriangles(indices, 0, false);

            // The vertices sit at the centres; the billboards reach this far around them.
            float bottom = -0.06f;
            mesh.bounds = new Bounds(new Vector3(0f, (top + bottom) * 0.5f, 0f), new Vector3(reach * 2f, top - bottom, reach * 2f));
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
