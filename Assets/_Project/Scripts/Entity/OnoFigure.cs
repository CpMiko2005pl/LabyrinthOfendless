using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Entity
{
    /// <summary>
    /// Ono's body: a tall veiled figure that never animates. It stands where the director puts
    /// it; a bullet stops in it and does nothing. Its feet are the transform's position.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OnoFigure : MonoBehaviour
    {
        public const string ObjectName = "Ono";

        private const float ColliderRadius = 0.38f;

        // Points the player's eye is tested against: shins, chest, head and both shoulders.
        private static readonly Vector3[] LocalSamples =
        {
            new Vector3(0f, 0.15f, 0f),
            new Vector3(0f, 0.5f, 0f),
            new Vector3(0f, 0.88f, 0f),
            new Vector3(-0.14f, 0.7f, 0f),
            new Vector3(0.14f, 0.7f, 0f),
        };

        /// <summary>Height of the figure, metres.</summary>
        public float Height { get; private set; } = 2.6f;

        /// <summary>Number of points <see cref="Sample"/> gives.</summary>
        public static int SampleCount => LocalSamples.Length;

        /// <summary>A point on the figure in the scene, for line-of-sight tests (index below <see cref="SampleCount"/>).</summary>
        public Vector3 Sample(int index)
        {
            Vector3 local = LocalSamples[index];
            Transform t = transform;
            Vector3 right = t.right * (local.x * Height);
            return t.position + right + Vector3.up * (local.y * Height);
        }

        /// <summary>Builds the figure from <see cref="OnoFigureAsset"/> in Resources; inactive until placed.</summary>
        public static OnoFigure Create()
        {
            var root = new GameObject(ObjectName);
            root.SetActive(false);
            var figure = root.AddComponent<OnoFigure>();
            var asset = Resources.Load<OnoFigureAsset>(OnoFigureAsset.ResourcePath);
            if (asset == null || asset.Model == null)
            {
                Debug.LogWarning("[Ono] No figure asset at Resources/" + OnoFigureAsset.ResourcePath + "; run Tools/Labyrinth/Ono/Build Figure. Ono stays invisible.");
            }
            else
            {
                figure.Build(asset);
            }

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = ColliderRadius;
            capsule.height = figure.Height;
            capsule.center = new Vector3(0f, figure.Height * 0.5f, 0f);
            // The enemy layer stops bullets and the player, but not anyone's line of sight.
            root.layer = GameLayers.Enemy;
            return figure;
        }

        private void Build(OnoFigureAsset asset)
        {
            Height = asset.Height;
            GameObject model = Instantiate(asset.Model, transform, false);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (asset.Material != null)
                {
                    var materials = new Material[renderer.sharedMaterials.Length];
                    for (int i = 0; i < materials.Length; i++)
                    {
                        materials[i] = asset.Material;
                    }

                    renderer.sharedMaterials = materials;
                }

                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            // Bounds in the root's space from the meshes themselves (renderer bounds are empty while inactive).
            Bounds bounds = default;
            bool any = false;
            Matrix4x4 toRoot = transform.worldToLocalMatrix;
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null)
                {
                    continue;
                }

                Bounds mesh = filter.sharedMesh.bounds;
                Matrix4x4 matrix = toRoot * filter.transform.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 local = mesh.center + Vector3.Scale(mesh.extents, new Vector3(
                        (corner & 1) == 0 ? -1f : 1f,
                        (corner & 2) == 0 ? -1f : 1f,
                        (corner & 4) == 0 ? -1f : 1f));
                    Vector3 point = matrix.MultiplyPoint3x4(local);
                    if (any)
                    {
                        bounds.Encapsulate(point);
                    }
                    else
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        any = true;
                    }
                }
            }

            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying)
                {
                    Destroy(collider);
                }
                else
                {
                    DestroyImmediate(collider);
                }
            }

            if (!any || bounds.size.y < 0.01f)
            {
                return;
            }

            // Scale so the part above the buried base has the height, then stand that part on
            // the ground, centred on the feet.
            float cut = Mathf.Clamp(asset.BaseCut, 0f, 0.9f);
            float scale = asset.Height / (bounds.size.y * (1f - cut));
            float wide = scale * asset.Slender;
            model.transform.localScale = new Vector3(wide, scale, wide);
            float bottom = (bounds.min.y + bounds.size.y * cut) * scale;
            model.transform.localPosition = new Vector3(-bounds.center.x * wide, -bottom - asset.Sink, -bounds.center.z * wide);
            foreach (Transform child in model.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = GameLayers.Enemy;
            }
        }
    }
}
