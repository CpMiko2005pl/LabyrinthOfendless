using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Footprints
{
    /// <summary>
    /// Draws a <see cref="FootprintTrail"/> as one mesh of flat cards lying on the ground,
    /// each card showing one tile of the print atlas (Resources/Footprints, rendered in
    /// Blender by Tools/blender/footprints/make_prints.py): boot and bare foot, left and
    /// right. A card points the way its walker was heading — the toes lead — and a deeper
    /// print lies a little larger and darker. Older prints are fainter
    /// (<see cref="FootprintRules.Visibility"/>), which is how the player reads how long
    /// ago someone passed. Built like <c>Combat.BloodTrailView</c>: the mesh is rebuilt
    /// only when the trail changes and recoloured a few times a second, from arrays made
    /// once for the hard cap.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FootprintView : MonoBehaviour
    {
        /// <summary>Pictures in the atlas, a 2 x 2 grid.</summary>
        public const int Looks = 4;

        private const string MaterialPath = "Footprints/M_Footprints";
        private const float RecolourInterval = 0.25f;

        // The atlas tile covers this many metres; the print inside it is about 0.30 m long.
        private const float TileSize = 0.36f;

        private static readonly int[] Triangles = BuildTriangles();

        private readonly Vector3[] _vertices = new Vector3[FootprintTrail.Capacity * 4];
        private readonly Vector3[] _normals = new Vector3[FootprintTrail.Capacity * 4];
        private readonly Vector2[] _uvs = new Vector2[FootprintTrail.Capacity * 4];
        private readonly Color32[] _colours = new Color32[FootprintTrail.Capacity * 4];

        private FootprintTrail _trail;
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private int _builtVersion = -1;
        private float _recolourAt;

        public void Show(FootprintTrail trail)
        {
            _trail = trail;
            _mesh = new Mesh { name = "Footprints" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = Resources.Load<Material>(MaterialPath);
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.enabled = false;
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
            }
        }

        private void LateUpdate()
        {
            if (_trail == null || _renderer.sharedMaterial == null)
            {
                return;
            }

            if (_trail.Version != _builtVersion)
            {
                Rebuild();
            }
            else if (Time.time >= _recolourAt && _trail.Count > 0)
            {
                Recolour();
                _mesh.SetColors(_colours, 0, _trail.Count * 4);
            }
        }

        private void Rebuild()
        {
            _builtVersion = _trail.Version;
            int count = _trail.Count;
            _renderer.enabled = count > 0;
            _mesh.Clear();
            if (count == 0)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                int sequence = _trail.FirstSequence + i;
                Vector3 centre = _trail.PositionOf(sequence);
                Vector3 normal = _trail.NormalOf(sequence);
                Vector2 heading = _trail.HeadingOf(sequence);
                float half = TileSize * (0.92f + 0.13f * _trail.DepthOf(sequence)) * 0.5f;

                Vector3 along = Vector3.ProjectOnPlane(new Vector3(heading.x, 0f, heading.y), normal);
                along = (along.sqrMagnitude > 0.001f ? along.normalized : Vector3.forward) * half;
                Vector3 across = Vector3.Cross(normal, along);

                int v = i * 4;
                _vertices[v] = centre - along - across;
                _vertices[v + 1] = centre - along + across;
                _vertices[v + 2] = centre + along + across;
                _vertices[v + 3] = centre + along - across;
                for (int k = 0; k < 4; k++)
                {
                    _normals[v + k] = normal;
                }

                int look = _trail.LookOf(sequence);
                float u = (look % 2) * 0.5f;
                float w = (look / 2) * 0.5f;
                _uvs[v] = new Vector2(u, w);
                _uvs[v + 1] = new Vector2(u, w + 0.5f);
                _uvs[v + 2] = new Vector2(u + 0.5f, w + 0.5f);
                _uvs[v + 3] = new Vector2(u + 0.5f, w);
            }

            Recolour();
            _mesh.SetVertices(_vertices, 0, count * 4);
            _mesh.SetNormals(_normals, 0, count * 4);
            _mesh.SetUVs(0, _uvs, 0, count * 4);
            _mesh.SetColors(_colours, 0, count * 4);
            _mesh.SetTriangles(Triangles, 0, count * 6, 0);
            _mesh.RecalculateBounds();
        }

        private void Recolour()
        {
            _recolourAt = Time.time + RecolourInterval;
            for (int i = 0; i < _trail.Count; i++)
            {
                int sequence = _trail.FirstSequence + i;
                float wear = _trail.WearOf(sequence);
                float depth = _trail.DepthOf(sequence);
                // Fresh and deep presses DARKER (0.55 multiplier at a run, the
                // design's number for ash); as a print wears the multiplier climbs
                // back to 1 and the alpha falls away, so it fades into the ground.
                byte shade = (byte)(255f * FootprintRules.Darkness(wear, depth));
                byte alpha = (byte)(255f * FootprintRules.Alpha(wear, depth));
                var colour = new Color32(shade, shade, shade, alpha);
                int v = i * 4;
                _colours[v] = colour;
                _colours[v + 1] = colour;
                _colours[v + 2] = colour;
                _colours[v + 3] = colour;
            }
        }

        private static int[] BuildTriangles()
        {
            var triangles = new int[FootprintTrail.Capacity * 6];
            for (int i = 0; i < FootprintTrail.Capacity; i++)
            {
                int v = i * 4;
                int t = i * 6;
                // Clockwise seen along -normal, so the face shows from above.
                triangles[t] = v;
                triangles[t + 1] = v + 2;
                triangles[t + 2] = v + 1;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 3;
                triangles[t + 5] = v + 2;
            }

            return triangles;
        }
    }
}
