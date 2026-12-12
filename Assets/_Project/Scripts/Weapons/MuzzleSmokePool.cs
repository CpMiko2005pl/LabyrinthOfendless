using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>
    /// A few smoke cards from the Kenney particle pack. The pool is built once; a shot only wakes a card.
    /// </summary>
    public sealed class MuzzleSmokePool : MonoBehaviour
    {
        public const int Capacity = 8;
        public const float Duration = 0.9f;

        private readonly Slot[] _slots = new Slot[Capacity];
        private Material[] _frames;
        private int _next;

        public static MuzzleSmokePool Create(Transform parent)
        {
            var host = new GameObject("Muzzle smoke") { layer = GameLayers.Player };
            host.transform.SetParent(parent, false);
            var pool = host.AddComponent<MuzzleSmokePool>();
            pool.Build();
            return pool;
        }

        // Subscribed for the pool's whole life, so cards still follow a world shift while the view model
        // is switched off (the sketchbook does that).
        private void Awake()
        {
            WorldEvents.OriginShifted -= OnOriginShifted;
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        // Nothing ticks the cards while the host is off, so hide the live ones instead of leaving them hanging.
        private void OnEnable()
        {
            SetLiveVisible(true);
        }

        private void OnDisable()
        {
            SetLiveVisible(false);
        }

        private void SetLiveVisible(bool visible)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (_slots[i] != null && _slots[i].Live && _slots[i].Renderer != null)
                {
                    _slots[i].Renderer.enabled = visible;
                }
            }
        }

        private void OnDestroy()
        {
            WorldEvents.OriginShifted -= OnOriginShifted;
            if (_frames != null)
                foreach (Material frame in _frames) Destroy(frame);

            for (int i = 0; i < Capacity; i++)
            {
                if (_slots[i] != null && _slots[i].Transform != null)
                {
                    Destroy(_slots[i].Transform.gameObject);
                }
            }
        }

        public void Play(Transform muzzle)
        {
            if (_frames == null)
            {
                return;
            }

            Wake(muzzle, 0.08f, 0.2f);
            Wake(muzzle, 0.12f, 0.28f);
        }

        public void Tick(float deltaTime, Transform camera)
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

                float t = slot.Age / Duration;
                slot.Transform.position += slot.Drift * deltaTime;
                float size = Mathf.Lerp(slot.StartSize, slot.StartSize * 2.4f, t);
                slot.Transform.localScale = new Vector3(size, size, 1f);
                slot.Color.a = 0.48f * (1f - t);
                slot.Block.SetColor("_BaseColor", slot.Color);
                slot.Renderer.SetPropertyBlock(slot.Block);
                Vector3 towardCamera = camera.position - slot.Transform.position;
                if (towardCamera.sqrMagnitude > 0.0001f)
                {
                    slot.Transform.rotation = Quaternion.LookRotation(towardCamera, Vector3.up);
                }
            }
        }

        private void Wake(Transform muzzle, float start, float rise)
        {
            Slot slot = _slots[_next];
            _next = (_next + 1) % Capacity;
            slot.Live = true;
            slot.Age = 0f;
            slot.StartSize = start;
            slot.Drift = muzzle.up * rise + muzzle.right * Random.Range(-0.15f, 0.15f) - muzzle.forward * 0.05f;
            slot.Transform.position = muzzle.position + muzzle.forward * 0.04f;
            slot.Transform.localScale = new Vector3(start, start, 1f);
            slot.Color.a = 0.48f;
            slot.Block.SetColor("_BaseColor", slot.Color);
            slot.Renderer.SetPropertyBlock(slot.Block);
            slot.Renderer.enabled = true;
        }

        private void OnOriginShifted(Vector3 offset)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (_slots[i] != null && _slots[i].Live)
                {
                    _slots[i].Transform.position += offset;
                }
            }
        }

        private static Material MakeMaterial(Shader shader, Texture2D texture)
        {
            var material = new Material(shader);
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.renderQueue = 3000;
            return material;
        }

        private void Build()
        {
            Shader shader = Resources.Load<Shader>("ShotMask");
            Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            Texture2D first = Resources.Load<Texture2D>("smoke_01");
            if (shader == null || quad == null || first == null)
            {
                return;
            }

            Material firstFrame = MakeMaterial(shader, first);
            Texture2D second = Resources.Load<Texture2D>("smoke_04");
            Texture2D third = Resources.Load<Texture2D>("smoke_08");
            _frames = new Material[]
            {
                firstFrame,
                second != null ? MakeMaterial(shader, second) : firstFrame,
                third != null ? MakeMaterial(shader, third) : firstFrame,
            };

            for (int i = 0; i < Capacity; i++)
            {
                var card = new GameObject("Smoke") { layer = GameLayers.Player };
                card.transform.SetParent(null);
                var filter = card.AddComponent<MeshFilter>();
                filter.sharedMesh = quad;
                var renderer = card.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _frames[i % _frames.Length];
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.enabled = false;
                var block = new MaterialPropertyBlock();
                _slots[i] = new Slot
                {
                    Transform = card.transform,
                    Renderer = renderer,
                    Block = block,
                    Color = new Color(0.62f, 0.6f, 0.56f, 0f),
                };
            }
        }

        private sealed class Slot
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block;
            public Color Color;
            public Vector3 Drift;
            public float StartSize;
            public float Age;
            public bool Live;
        }
    }
}
