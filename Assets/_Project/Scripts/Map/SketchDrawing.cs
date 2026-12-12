using System.Collections.Generic;
using LabyrinthOfEndless.Core;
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

        private void Awake()
        {
            _mesh = new Mesh { name = "Field notes", indexFormat = IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _material = new Material(Resources.Load<Shader>("Sketchbook/SketchPaper"));
            _material.SetTexture("_BaseMap", Resources.Load<Texture2D>("Sketchbook/FieldBook"));
            var beam = transform.parent.Find("Flashlight");
            if (beam != null) _lamp = beam.GetComponent<Light>();
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void LateUpdate()
        {
            _material.SetFloat(Daylight, 1f - Atmosphere.Darkness);
            _material.SetFloat(Lamp, _lamp != null && _lamp.isActiveAndEnabled ? Mathf.Clamp01(_lamp.intensity) : 0f);
        }

        public void Draw(SketchPage page)
        {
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
            _center = (min + max) * .5f;
            _scale = Mathf.Min(.035f, .84f / (max.x - min.x + 2), .48f / (max.y - min.y + 2));
            foreach (var link in page.links)
            {
                var a = new Vector2(link.x % page.columns, link.x / page.columns);
                var b = new Vector2(link.y % page.columns, link.y / page.columns);
                Stroke(a, b, link == page.lastLink ? .008f : .005f);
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

        private Vector2 Project(Vector2 p) => (p - _center) * _scale;

        private Vector2 PencilPoint(Vector2 p)
        {
            float wobble = Mathf.Min(.0016f, _scale * .085f);
            return Project(p) + wobble * new Vector2(Mathf.Sin(p.x * 17 + p.y), Mathf.Cos(p.y * 13 + p.x));
        }

        private void Stroke(Vector2 a, Vector2 b, float width)
        {
            a = PencilPoint(a);
            b = PencilPoint(b);
            Vector2 axis = b - a;
            Quad((a + b) * .5f, axis, Vector2.Perpendicular(axis).normalized * width,
                180, 924, 246, 937, -.0007f);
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
