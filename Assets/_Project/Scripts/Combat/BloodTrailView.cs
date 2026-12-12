using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Combat
{
    /// <summary>
    /// Draws the drops of a <see cref="BloodTrail"/> as one mesh of flat cards lying on the
    /// ground, each showing one of the <see cref="Looks"/> pictures from the blood atlas
    /// (Resources/Blood). A fresh drop is wet and red; it darkens as it dries and fades away
    /// at the end. The mesh is rebuilt only when the trail changes and recoloured a few times a
    /// second, from arrays made once.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BloodTrailView : MonoBehaviour
    {
        /// <summary>Pictures in the atlas, a 2 x 2 grid.</summary>
        public const int Looks = 4;

        private const string MaterialPath = "Blood/M_BloodDrops";
        private const float RecolourInterval = 0.25f;

        // Wear at which a drop starts to fade, and how dark a dried drop gets.
        private const float FadeFrom = 0.8f;
        private const float DriedShade = 0.55f;

        private static readonly int[] Triangles = BuildTriangles();

        private readonly Vector3[] _vertices = new Vector3[BloodTrail.Capacity * 4];
        private readonly Vector3[] _normals = new Vector3[BloodTrail.Capacity * 4];
        private readonly Vector2[] _uvs = new Vector2[BloodTrail.Capacity * 4];
        private readonly Color32[] _colours = new Color32[BloodTrail.Capacity * 4];

        private BloodTrail _trail;
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private int _builtVersion = -1;
        private float _recolourAt;

        public void Show(BloodTrail trail)
        {
            _trail = trail;
            _mesh = new Mesh { name = "BloodDrops" };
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
                float half = _trail.SizeOf(sequence) * 0.5f;

                // A turn of its own for every drop, so the same picture never lies the same way.
                float angle = (sequence * 2.3999632f) % (Mathf.PI * 2f);
                Vector3 along = Vector3.ProjectOnPlane(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)), normal).normalized * half;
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
                float wear = _trail.WearOf(_trail.FirstSequence + i);
                byte shade = (byte)(255f * Mathf.Lerp(1f, DriedShade, Mathf.Clamp01(wear / FadeFrom)));
                byte alpha = (byte)(255f * (1f - Mathf.Clamp01((wear - FadeFrom) / (1f - FadeFrom))));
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
            var triangles = new int[BloodTrail.Capacity * 6];
            for (int i = 0; i < BloodTrail.Capacity; i++)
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
