using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>
    /// Four muzzle-flash frames from the Kenney particle pack, reused so a shot allocates nothing.
    /// The point light that lights the walls lives on the view model and stays on for the same 0.05 s.
    /// </summary>
    public sealed class MuzzleFlashPool : MonoBehaviour
    {
        public const int Capacity = 4;
        public const float Duration = 0.05f;

        private const float Width = 0.22f;
        private const float Height = 0.32f;
        private const float Forward = 0.12f;

        private readonly Slot[] _slots = new Slot[Capacity];
        private Material[] _frames;
        private int _next;

        public static MuzzleFlashPool Create(Transform muzzle)
        {
            var host = new GameObject("Muzzle flashes") { layer = GameLayers.Player };
            host.transform.SetParent(muzzle, false);
            var pool = host.AddComponent<MuzzleFlashPool>();
            pool.Build(muzzle);
            return pool;
        }

        public void Play(Transform muzzle, Transform camera)
        {
            if (_frames == null)
            {
                return;
            }

            Slot slot = _slots[_next];
            _next = (_next + 1) % Capacity;
            slot.Live = true;
            slot.Age = 0f;
            slot.Frame = 0;
            slot.Transform.localPosition = new Vector3(0f, 0f, Forward);
            slot.Transform.localScale = new Vector3(Width, Height, 1f);
            slot.Renderer.sharedMaterial = _frames[0];
            slot.Renderer.enabled = true;
            Face(slot, muzzle, camera);
        }

        public void Tick(float deltaTime, Transform muzzle, Transform camera)
        {
            if (_frames == null || deltaTime <= 0f)
            {
                return;
            }

            for (int i = 0; i < Capacity; i++)
            {
                Slot slot = _slots[i];
                if (!slot.Live)
                {
                    continue;
                }

                slot.Age += deltaTime;
                if (slot.Age >= Duration)
                {
                    slot.Live = false;
                    slot.Renderer.enabled = false;
                    continue;
                }

                int frame = (int)(slot.Age / Duration * Capacity);
                if (frame >= Capacity)
                {
                    frame = Capacity - 1;
                }

                if (frame != slot.Frame)
                {
                    slot.Frame = frame;
                    slot.Renderer.sharedMaterial = _frames[frame];
                }

                Face(slot, muzzle, camera);
            }
        }

        private void Build(Transform muzzle)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (shader == null || quad == null)
            {
                return;
            }

            _frames = new Material[Capacity];
            for (int i = 0; i < Capacity; i++)
            {
                Texture2D texture = Resources.Load<Texture2D>("muzzle_0" + (i + 1).ToString());
                if (texture == null)
                {
                    _frames = null;
                    return;
                }

                var material = new Material(shader);
                material.SetTexture("_BaseMap", texture);
                material.SetColor("_BaseColor", new Color(1f, 0.86f, 0.62f, 1f));
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.One);
                material.SetFloat("_DstBlend", (float)BlendMode.One);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = 3100;
                _frames[i] = material;
            }

            for (int i = 0; i < Capacity; i++)
            {
                var card = new GameObject("Flash") { layer = GameLayers.Player };
                card.transform.SetParent(muzzle, false);
                var filter = card.AddComponent<MeshFilter>();
                filter.sharedMesh = quad;
                var renderer = card.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _frames[0];
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.enabled = false;
                _slots[i] = new Slot { Transform = card.transform, Renderer = renderer };
            }
        }

        private static void Face(Slot slot, Transform muzzle, Transform camera)
        {
            Vector3 towardCamera = camera.position - slot.Transform.position;
            if (towardCamera.sqrMagnitude < 0.0001f)
            {
                return;
            }

            slot.Transform.rotation = Quaternion.LookRotation(towardCamera, muzzle.forward);
        }

        private sealed class Slot
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public float Age;
            public int Frame;
            public bool Live;
        }
    }
}
