using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Map
{
    // One world-lit mesh. All visible surfaces, strokes and glyphs sample the scanned-style atlas.
    public sealed class SketchDrawing : MonoBehaviour
    {
        private const float AtlasSize = 1254f;
        private const float PaperHeight = 0.63f;
        private readonly List<Vector3> _vertices = new();
        private readonly List<Vector2> _uv = new();
        private readonly List<int> _indices = new();
        private Mesh _mesh;
        private Material _material;
        private Light _lamp;
        private static readonly int Daylight = Shader.PropertyToID("_Daylight");
        private static readonly int Lamp = Shader.PropertyToID("_Lamp");
        private Vector2 _center;
        private float _scale;
        private uint _seed;
        private SketchPage _framed;
        private readonly List<Vector2Int> _drawnLinks = new();

        private void Awake() => EnsureBuilt();

        // Idempotent, so the drawing also works where Awake has not run (EditMode tests).
        private void EnsureBuilt()
        {
            if (_mesh != null) return;
            _mesh = new Mesh { name = "Field notes", indexFormat = IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _material = new Material(Resources.Load<Shader>("Sketchbook/SketchPaper"));
            _material.SetTexture("_BaseMap", Resources.Load<Texture2D>("Sketchbook/FieldBook"));
            var beam = transform.parent != null ? transform.parent.Find("Flashlight") : null;
            if (beam != null) _lamp = beam.GetComponent<Light>();
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Links of the page that were stroked by the last <see cref="Draw"/>.</summary>
        public IReadOnlyList<Vector2Int> DrawnLinks => _drawnLinks;

        /// <summary>Where a page node (column, row) lands on the sheet, in sheet units.</summary>
        public Vector2 ToSheet(Vector2 node) => Project(node);

        private void LateUpdate()
        {
            _material.SetFloat(Daylight, 1f - Atmosphere.Darkness);
            _material.SetFloat(Lamp, _lamp != null && _lamp.isActiveAndEnabled ? Mathf.Clamp01(_lamp.intensity) : 0f);
        }

        public void Draw(SketchPage page)
        {
            EnsureBuilt();
            _drawnLinks.Clear();
            _vertices.Clear();
            _indices.Clear();
            _uv.Clear();
            Quad(Vector2.zero, Vector2.right, Vector2.up * PaperHeight, 0, 0, 1254, 790, 0f);
            Vector2 min = page.visits.Count > 0 ? page.visits[0] : Vector2.zero;
            Vector2 max = min;
            foreach (Vector2Int node in page.visits)
            {
                min = Vector2.Min(min, node);
                max = Vector2.Max(max, node);
            }
            foreach (RectInt room in page.chambers)
            {
                min = Vector2.Min(min, room.min - Vector2.one * .5f);
                max = Vector2.Max(max, room.max - Vector2.one * .5f);
            }
            // Keep the frame still until a new discovery reaches the inner margin.
            Vector2 half = new(.395f, .215f);
            Vector2 extent = (max - min) * .5f;
            float fit = Mathf.Min(half.x / Mathf.Max(1, extent.x), half.y / Mathf.Max(1, extent.y));
            float step = Mathf.Floor(Mathf.Log(fit / .15f, 1.16f));
            float scale = .15f * Mathf.Pow(1.16f, step);
            Vector2 middle = (min + max) * .5f;
            Vector2 drift = middle - _center;
            if (_framed != page || scale != _scale ||
                (Mathf.Abs(drift.x) + extent.x) * scale > .414f ||
                (Mathf.Abs(drift.y) + extent.y) * scale > .228f)
            {
                _framed = page;
                _center = middle;
                _scale = scale;
            }
            _seed = (uint)((MazeWorld.Instance != null ? MazeWorld.Instance.Seed : 0) ^ page.region.x * 71993 ^ page.region.y * 193939);
            foreach (var link in page.links)
            {
                var a = new Vector2(link.x % page.columns, link.x / page.columns);
                var b = new Vector2(link.y % page.columns, link.y / page.columns);
                Stroke(a, b, link == page.lastLink ? .008f : .005f);
                _drawnLinks.Add(link);
            }
            foreach (var room in page.chambers)
            {
                Vector2 a = room.min - Vector2.one * .5f;
                Vector2 c = room.max - Vector2.one * .5f;
                Vector2 b = new(c.x, a.y);
                Vector2 d = new(a.x, c.y);
                Stroke(a,b,.005f);
                Stroke(b,c,.005f);
                Stroke(c,d,.005f);
                Stroke(d,a,.005f);
            }
            foreach (var mark in page.marks)
            {
                int left = (mark.z - 1) * 250;
                float size = Mathf.Clamp(_scale * 2f, .024f, .065f);
                Quad(Project(new Vector2(mark.x,mark.y)), Vector2.right * size,
                    Vector2.up * size * .82f, left, 1018, left + 250, 1223, -.0015f);
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetUVs(0,_uv);
            _mesh.SetTriangles(_indices,0);
            _mesh.RecalculateNormals();
        }

        private Vector2 Project(Vector2 p) => (p - _center) * _scale + Vector2.up * .016f;

        // Local random stream, independent of visit order and of gameplay RNG.
        private void Stroke(Vector2 a, Vector2 b, float width)
        {
            uint state = _seed ^ (uint)(a.x * 2 + 1) * 73856093u ^ (uint)(a.y * 2 + 1) * 19349663u
                ^ (uint)(b.x * 2 + 1) * 83492791u ^ (uint)(b.y * 2 + 1) * 2654435761u;
            float Next()
            {
                state = unchecked(state * 1664525u + 1013904223u);
                return (state >> 8) / 16777216f;
            }

            Vector2 start = Project(a);
            Vector2 axis = Project(b) - start;
            Vector2 normal = Vector2.Perpendicular(axis).normalized;
            float shake = Mathf.Min(.0045f, _scale * .145f);
            int passes = Next() < .32f ? 2 : 1;
            int count = Mathf.Clamp(Mathf.CeilToInt(axis.magnitude / .009f), 3, 80);
            for (int pass = 0; pass < passes; pass++)
            {
                float offset = pass == 0 ? 0f : (Next() < .5f ? -1 : 1) * shake;
                float from = (.7f - 2f * Next()) * shake;
                float to = axis.magnitude + (1.3f - 2f * Next()) * shake;
                float bend = (Next() * 2 - 1) * shake;
                float pressure = .6f + Next() * .6f;
                float jitter = 0;
                for (int j = 0; j <= count; j++)
                {
                    float t = (float)j / count;
                    jitter = .55f * jitter + (Next() - .5f) * shake;
                    pressure = .55f * pressure + .45f * (.5f + Next());
                    Vector2 point = start + axis.normalized * Mathf.Lerp(from, to, t)
                        + normal * (offset + bend * Mathf.Sin(Mathf.PI * t) + jitter);
                    float radius = width * pressure * (pass == 0 ? .93f : .52f);
                    if (j == 0 || j == count) radius *= .65f;
                    int i = _vertices.Count;
                    int x = 181 + Mathf.RoundToInt(t * 63);
                    Vertex(point - normal * radius, -.0007f, x, 937);
                    Vertex(point + normal * radius, -.0007f, x, 924);
                    if (j == 0) continue;
                    _indices.Add(i-2); _indices.Add(i-1); _indices.Add(i+1);
                    _indices.Add(i-2); _indices.Add(i+1); _indices.Add(i);
                }
            }
        }

        private void Quad(Vector2 center, Vector2 x, Vector2 y, int left, int top, int right, int bottom, float z)
        {
            int i = _vertices.Count;
            x *= .5f;
            y *= .5f;
            Vertex(center-x-y,z,left,bottom);
            Vertex(center-x+y,z,left,top);
            Vertex(center+x+y,z,right,top);
            Vertex(center+x-y,z,right,bottom);
            _indices.Add(i); _indices.Add(i+1); _indices.Add(i+2);
            _indices.Add(i); _indices.Add(i+2); _indices.Add(i+3);
        }

        private void Vertex(Vector2 p, float z, int x, int y)
        {
            _vertices.Add(new Vector3(p.x,p.y,z));
            _uv.Add(new Vector2(x/AtlasSize, 1f-y/AtlasSize));
        }

        private void OnDestroy()
        {
            Destroy(_mesh);
            Destroy(_material);
        }
    }
}
