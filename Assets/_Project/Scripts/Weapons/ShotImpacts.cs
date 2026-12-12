using System;
using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>Short bursts and persistent marks have separate budgets. Marks follow moving doors.</summary>
    public sealed class ShotImpacts : MonoBehaviour
    {
        public const int BloodLimit = 20;
        // Unity preserves these slots across Editor script reloads.
        private Card[] _blood = new Card[BloodLimit];
        private int _stain;
        private Material _bloodMask;
        public const int MarkLimit = 40;
        public const int BurstLimit = 24;
        private Card[] _marks = new Card[MarkLimit];
        private Card[] _bursts = new Card[BurstLimit];
        private int _mark, _burst;
        private Material _dust, _chips, _spark, _scar;
        private Transform _view;

        public static ShotImpacts Create(Transform view)
        {
            var pool = new GameObject("Shot impacts").AddComponent<ShotImpacts>();
            pool._view = view;
            var shader = Resources.Load<Shader>("ShotMask");
            pool._dust = Mask(shader, "smoke_04");
            pool._chips = Mask(shader, "dirt_02");
            pool._spark = Mask(shader, "dirt_01");
            pool._scar = Mask(shader, "scorch_01");
            pool._bloodMask = Mask(shader, "Blood/blood_drops");
            pool._bloodMask.SetFloat("_Blood", 1f);
            pool.Build(pool._blood, "Blood stain");
            pool.Build(pool._marks, "Scar");
            pool.Build(pool._bursts, "Debris");
            return pool;
        }

        private static Material Mask(Shader shader, string path)
        {
            var material = new Material(shader);
            material.SetTexture("_BaseMap", Resources.Load<Texture2D>(path));
            return material;
        }

        private void Build(Card[] cards, string label)
        {
            Mesh mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            for (int i = 0; i < cards.Length; i++)
            {
                var obj = new GameObject(label);
                obj.transform.SetParent(transform, false);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = obj.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
                cards[i] = new Card { Node = obj.transform, Renderer = renderer };
            }
        }

        private void OnEnable() => WorldEvents.OriginShifted += Shift;
        private void OnDisable() => WorldEvents.OriginShifted -= Shift;
        private void Shift(Vector3 delta) => transform.position += delta;

        private void OnDestroy()
        {
            Release(_dust);
            Release(_chips);
            Release(_spark);
            Release(_scar);
            Release(_bloodMask);
        }

        private static void Release(Material material)
        {
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }

        public void Play(ShotResult shot)
        {
            if (!shot.HitSomething) return;
            if (shot.HitDamageable)
            {
                Blood(shot.Point, shot.Normal);
                return;
            }
            if (!shot.Collider) return;
            Vector3 point = shot.Point;
            Vector3 normal = shot.Normal;
            if (WorldWater.IsInWater(point))
            {
                float surface = WorldWater.GroundHeightAt(point) + WorldWater.DepthAt(point);
                if (point.y <= surface + 0.01f)
                {
                    point.y = surface;
                    Burst(point, Vector3.up, _chips, new Color(.73f, .85f, .89f), .48f, .32f, 1.65f);
                    Burst(point, Vector3.up, _dust, new Color(.51f, .66f, .7f, .6f), .35f, .25f, .55f);
                    return;
                }
            }

            Surface surfaceType = Classify(shot.Collider);
            bool metal = surfaceType == Surface.Metal;
            bool wood = surfaceType == Surface.Wood;
            Color tint = wood ? new Color(.55f, .36f, .2f) : new Color(.55f, .54f, .49f);
            Mark(_marks, ref _mark, shot.Collider.transform, point, normal, _scar,
                new Color(.025f, .02f, .016f, 1.6f), metal ? .09f : .155f);
            Burst(point, normal, _dust, tint, .47f, .52f, .47f);
            Burst(point, normal, metal ? _spark : _chips,
                metal ? new Color(5f, 2.2f, .55f) : tint, .32f, metal ? .14f : .26f, 1.5f);
        }

        private void Blood(Vector3 point, Vector3 normal)
        {
            Burst(point, normal, _bloodMask, new Color(.65f, .48f, .48f, .72f), .46f, .27f, .85f);
            Burst(point, normal, _chips, new Color(.31f, .012f, .018f), .62f, .35f, 1.45f);
            if (!Physics.Raycast(point + Vector3.up * .1f, Vector3.down, out RaycastHit floor,
                3f, GameLayers.GroundMask, QueryTriggerInteraction.Ignore) || WorldWater.IsInWater(floor.point))
                return;
            Mark(_blood, ref _stain, floor.transform, floor.point, floor.normal,
                _bloodMask, new Color(.52f, .43f, .43f, .89f), .48f);
        }

        private enum Surface { Stone, Wood, Metal }

        private static Surface Classify(Collider hit)
        {
            if (hit.gameObject.layer == GameLayers.Ground || hit.gameObject.layer == GameLayers.Wall && !hit.transform.parent) return Surface.Stone;
            for (Transform node = hit.transform; node; node = node.parent)
            {
                string label = node.name;
                if ((Has(label, "iron") && !Has(label, "environment")) || Has(label, "metal") || Has(label, "grate") ||
                    Has(label, "brass") || Has(label, "steel")) return Surface.Metal;
                if (Has(label, "door") || Has(label, "wood") || Has(label, "crate")) return Surface.Wood;
            }
            return Surface.Stone;
        }

        private static bool Has(string label, string token) =>
            label.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;

        private static void Mark(Card[] cards, ref int next, Transform anchor, Vector3 point,
            Vector3 normal, Material material, Color tint, float size)
        {
            Card card = cards[next];
            next = (next + 1) % cards.Length;
            card.Anchor = anchor;
            card.Local = anchor.InverseTransformPoint(point + normal * .004f);
            card.Rotation = Quaternion.Inverse(anchor.rotation) * Quaternion.LookRotation(normal)
                * Quaternion.Euler(0, 0, UnityEngine.Random.Range(0f, 360f));
            card.Follow();
            card.Show(material, tint, size);
        }

        private void Burst(Vector3 point, Vector3 normal, Material material, Color tint,
            float size, float life, float speed)
        {
            Card card = _bursts[_burst];
            _burst = (_burst + 1) % BurstLimit;
            card.Node.SetPositionAndRotation(point + normal * .025f, _view.rotation);
            card.Velocity = normal * speed;
            card.Size = size;
            card.Frame = Time.frameCount;
            card.Age = 0;
            card.Life = life;
            card.Show(material, tint, size * .5f);
        }

        private void LateUpdate()
        {
            if (!_view) { Destroy(gameObject); return; }
            Follow(_marks);
            Follow(_blood);
            float dt = Time.deltaTime;
            foreach (Card card in _bursts)
            {
                if (!card.Renderer.enabled) continue;
                if (card.Frame == Time.frameCount) continue;
                card.Age += dt;
                float t = card.Age / card.Life;
                if (t >= 1f) { card.Renderer.enabled = false; continue; }
                card.Node.position += card.Velocity * dt;
                card.Node.rotation = _view.rotation;
                if (card.Renderer.sharedMaterial != _dust) card.Velocity += Physics.gravity * dt;
                card.Apply(card.Size * (.5f + t), 1f - t);
            }
        }

        private static void Follow(Card[] cards)
        {
            foreach (Card card in cards)
                if (card.Renderer.enabled) card.Follow();
        }

        [Serializable]
        private sealed class Card
        {
            private static readonly int Tint = Shader.PropertyToID("_BaseColor");
            private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
            private Color _color;
            public Transform Node, Anchor;
            public MeshRenderer Renderer;
            public Vector3 Local, Velocity;
            public Quaternion Rotation;
            public int Frame;
            public float Size, Age, Life;

            public void Follow()
            {
                if (!Anchor || !Anchor.gameObject.activeInHierarchy) { Renderer.enabled = false; return; }
                Node.SetPositionAndRotation(Anchor.TransformPoint(Local), Anchor.rotation * Rotation);
            }

            public void Show(Material material, Color tint, float size)
            {
                Renderer.sharedMaterial = material;
                _color = tint;
                Apply(size, 1f);
                Renderer.enabled = true;
            }

            public void Apply(float size, float opacity)
            {
                Node.localScale = new Vector3(size, size, 1);
                Color tint = _color;
                tint.a *= opacity;
                _block.SetColor(Tint, tint);
                Renderer.SetPropertyBlock(_block);
            }
        }
    }
}

