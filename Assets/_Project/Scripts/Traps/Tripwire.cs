using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration.Props;
using UnityEngine;

namespace LabyrinthOfEndless.Traps
{
    /// <summary>
    /// One bell line in the scene: two stakes at the foot of the pillars, a cord at shin height
    /// and three small bells. Built from <see cref="TrapLook"/>; rings, swings the bells and
    /// announces the noise (<see cref="Noise.Emit"/>), which brings the hunters to look.
    /// </summary>
    public sealed class Tripwire : MonoBehaviour
    {
        /// <summary>How far the ring carries for the enemies' hearing.</summary>
        public const float NoiseRadius = 42f;

        /// <summary>A line rings at most once in this many seconds.</summary>
        public const float RingCooldown = 3.5f;

        /// <summary>Stakes stand this far out from the pillar faces.</summary>
        private const float StakeInset = 0.07f;

        /// <summary>Bells are shepherd-sized (about 9 cm), the cord a finger thick, so they read at a few metres.</summary>
        private const float BellScale = 1.5f;

        private const float CordThickness = 1.7f;

        private static readonly float[] BellAt = { 0.31f, 0.5f, 0.68f };

        private Transform[] _bells;
        private float[] _bellPhase;
        private float[] _bellYaw;
        private AudioSource _audio;
        private TrapLook _look;
        private float _rungAt = float.NegativeInfinity;
        private float _swing;
        private float _swingStrength;
        private System.Random _random;

        public TrapSite Site { get; private set; }
        public TrapOwner Owner { get; private set; }

        /// <summary>Left end of the cord on the floor (scene).</summary>
        public Vector3 EndA { get; private set; }

        /// <summary>Right end of the cord on the floor (scene).</summary>
        public Vector3 EndB { get; private set; }

        /// <summary>Middle of the line on the floor (scene).</summary>
        public Vector3 Centre => (EndA + EndB) * 0.5f;

        public Collider Body { get; private set; }

        /// <summary>Times this line has rung (tests, logs).</summary>
        public int RingCount { get; private set; }

        public static Tripwire Create(TrapLook look, TrapSite site, TrapOwner owner, Vector3 endA, Vector3 endB, Transform parent)
        {
            var root = new GameObject($"Bell Line {site.Id:X}");
            root.transform.SetParent(parent, false);
            root.layer = GameLayers.Interactable;
            var wire = root.AddComponent<Tripwire>();
            wire.Build(look, site, owner, endA, endB);
            return wire;
        }

        public void Shift(Vector3 offset)
        {
            EndA += offset;
            EndB += offset;
        }

        /// <summary>Rings the bells unless they rang a moment ago; returns whether they did.</summary>
        public bool Ring(GameObject source, float strength = 1f)
        {
            if (Time.time - _rungAt < RingCooldown)
            {
                return false;
            }

            _rungAt = Time.time;
            _swing = 0f;
            _swingStrength = Mathf.Clamp01(strength);
            RingCount++;
            if (_look != null && _look.Ring != null && _look.Ring.Length > 0)
            {
                AudioClip clip = _look.Ring[_random.Next(_look.Ring.Length)];
                if (clip != null)
                {
                    _audio.pitch = 0.94f + (float)_random.NextDouble() * 0.12f;
                    _audio.PlayOneShot(clip, _look.RingVolume * Mathf.Lerp(0.55f, 1f, _swingStrength));
                }
            }

            Noise.Emit(Centre + Vector3.up * TrapCrossing.CordHeight, NoiseRadius * Mathf.Lerp(0.6f, 1f, _swingStrength), gameObject);
            return true;
        }

        /// <summary>A faint touch of one bell, while the line is handled with care.</summary>
        public void Tink()
        {
            if (_look != null && _look.Tink != null)
            {
                _audio.pitch = 0.95f + (float)_random.NextDouble() * 0.1f;
                _audio.PlayOneShot(_look.Tink, 0.5f);
            }

            _swing = 0f;
            _swingStrength = 0.12f;
        }

        private void Build(TrapLook look, TrapSite site, TrapOwner owner, Vector3 endA, Vector3 endB)
        {
            _look = look;
            Site = site;
            Owner = owner;
            EndA = endA;
            EndB = endB;
            _random = new System.Random(unchecked((int)site.Id ^ (int)(site.Id >> 32) ^ 0x5B11));
            _swing = 10f;

            Vector3 along = endB - endA;
            along.y = 0f;
            float length = Mathf.Max(0.5f, along.magnitude);
            Vector3 across = along / length;
            transform.SetPositionAndRotation(Centre, Quaternion.LookRotation(Vector3.Cross(across, Vector3.up), Vector3.up));

            // Local +X runs along the line from A to B; y = 0 is the floor at the centre. The cord model
            // runs one metre along an X axis (the FBX may export it toward -X), stretched to the length.
            float half = length * 0.5f - StakeInset;
            float lean = 4f + (float)_random.NextDouble() * 5f;
            uint seed = (uint)_random.Next();
            float floorA = endA.y - Centre.y;
            float floorB = endB.y - Centre.y;
            AddPart("Stake A", look.Stake, look.StakeMaterials, new Vector3(-half, floorA, 0f),
                Quaternion.Euler(0f, (float)_random.NextDouble() * 360f, -lean), Vector3.one, seed);
            AddPart("Stake B", look.Stake, look.StakeMaterials, new Vector3(half, floorB, 0f),
                Quaternion.Euler(0f, (float)_random.NextDouble() * 360f, lean), Vector3.one, seed + 17u);

            Vector3 tieA = new Vector3(-half + 0.02f, floorA + TrapCrossing.CordHeight, 0f);
            Vector3 tieB = new Vector3(half - 0.02f, floorB + TrapCrossing.CordHeight, 0f);
            Vector3 cordAlong = tieB - tieA;
            AddPart("Cord", look.Cord, look.CordMaterials, tieA,
                Quaternion.FromToRotation(look.Cord.bounds.center.x < 0f ? Vector3.left : Vector3.right, cordAlong.normalized) * Quaternion.Euler((float)_random.NextDouble() * 360f, 0f, 0f),
                new Vector3(cordAlong.magnitude, CordThickness, CordThickness), seed + 31u);

            _bells = new Transform[BellAt.Length];
            _bellPhase = new float[BellAt.Length];
            _bellYaw = new float[BellAt.Length];
            for (int i = 0; i < BellAt.Length; i++)
            {
                float t = BellAt[i] + ((float)_random.NextDouble() - 0.5f) * 0.08f;
                Vector3 at = Vector3.Lerp(tieA, tieB, t) + Vector3.down * 0.004f;
                _bellYaw[i] = (float)_random.NextDouble() * 360f;
                _bells[i] = AddPart($"Bell {i}", look.Bell, look.BellMaterials, at,
                    Quaternion.Euler(0f, _bellYaw[i], 0f), Vector3.one * BellScale, seed + 53u * (uint)(i + 1)).transform;
                _bellPhase[i] = (float)_random.NextDouble() * Mathf.PI * 2f;
            }

            var box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, (floorA + floorB) * 0.5f + 0.18f, 0f);
            box.size = new Vector3(length, 0.4f, 0.3f);
            Body = box;

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 1f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _audio.minDistance = 2f;
            _audio.maxDistance = look.RingAudibleDistance;
            _audio.dopplerLevel = 0f;
        }

        private GameObject AddPart(string name, Mesh mesh, Material[] materials, Vector3 position, Quaternion rotation, Vector3 scale, uint seed)
        {
            var part = new GameObject(name);
            part.transform.SetParent(transform, false);
            part.transform.SetLocalPositionAndRotation(position, rotation);
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.SetShaderUserValue(PropShading.Pack(0.85f, seed));
            return part;
        }

        private void Update()
        {
            if (_swing > 6f)
            {
                return;
            }

            _swing += Time.deltaTime;
            float decay = Mathf.Exp(-_swing * 1.6f) * _swingStrength;
            for (int i = 0; i < _bells.Length; i++)
            {
                float angle = 38f * decay * Mathf.Sin(_swing * (15f + i * 2.3f) + _bellPhase[i]);
                _bells[i].localRotation = Quaternion.Euler(angle, _bellYaw[i], 0f);
            }
        }
    }
}
