using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// A burning fire: a pit, a brazier, a wall torch or a lamp. Flames, rising embers, a warm
    /// flickering light and the crackle of the fire, each as its <see cref="FireStyle"/> asks.
    /// The prop system keeps the embers and the sound only within <see cref="PropSystem.FireRange"/>,
    /// gives a light only to the nearest few fires and a shadow only to the nearest one or two.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PropFire : MonoBehaviour
    {
        /// <summary>Light colour of the fire.</summary>
        public static readonly Color LightColor = new Color(1f, 0.55f, 0.26f);

        /// <summary>A lamp's flame burns a little yellower than wood.</summary>
        public static readonly Color LampColor = new Color(1f, 0.64f, 0.34f);

        public const float LightIntensity = 10f;
        public const float LightRange = 11f;

        /// <summary>How far the crackle of a fire pit carries, metres.</summary>
        public const float SoundRange = 25f;

        private float _seed;
        private Vector3 _lightHome;
        private bool _near;
        private bool _lit;
        private bool _soundStarted;
        private FireProfile _profile;
        private bool _guttering;

        public Light Light { get; private set; }

        public ParticleSystem Embers { get; private set; }

        public MeshRenderer Flames { get; private set; }

        /// <summary>The object the crackle plays on; null for a fire that makes no sound.</summary>
        public GameObject SoundHost { get; private set; }

        public AudioClip Clip { get; private set; }

        public FireStyle Style { get; private set; }

        public FireProfile Profile => _profile;

        /// <summary>
        /// Renderers that glow while the fire burns (the logs, a torch's head, lamp glass); the
        /// builder sets their burning bit when it places the fire.
        /// </summary>
        public MeshRenderer[] Glowing { get; internal set; }

        /// <summary>True while the viewer is within range: embers fly and the fire crackles.</summary>
        public bool IsNear => _near;

        /// <summary>True while the fire has a light of its own.</summary>
        public bool IsLit => _lit;

        internal void Initialize(FireStyle style, Light light, ParticleSystem embers, MeshRenderer flames, GameObject soundHost, AudioClip clip, uint seed)
        {
            Style = style;
            _profile = FireProfile.Get(style);
            Light = light;
            Embers = embers;
            Flames = flames;
            SoundHost = soundHost;
            Clip = clip;
            _seed = (seed & 0xFFFF) / 655.36f;
            _lightHome = light.transform.localPosition;
            _near = true;
            _lit = true;
            SetNear(false);
            SetLit(false);
        }

        /// <summary>
        /// Readies a fire taken from the pool for another prop: a flicker of its own, no light,
        /// no shadows, and quiet until the viewer comes near.
        /// </summary>
        internal void Rebind(uint seed)
        {
            _seed = (seed & 0xFFFF) / 655.36f;
            SetShadows(false);
            _near = true;
            _lit = true;
            SetNear(false);
            SetLit(false);
        }

        /// <summary>Switches the embers, the sound and the flicker on or off.</summary>
        internal void SetNear(bool near)
        {
            if (near == _near)
            {
                return;
            }

            _near = near;
            if (Embers != null)
            {
                if (near)
                {
                    Embers.Play(true);
                }
                else
                {
                    Embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            if (SoundHost != null)
            {
                SoundHost.SetActive(near);
                if (near && !_soundStarted && Clip != null)
                {
                    _soundStarted = true;
                    PropSounds.StartLoop(SoundHost, Clip, 2f, 0f, _profile.SoundRange, _profile.SoundVolume);
                }
            }

            UpdateEnabled();
        }

        /// <summary>Gives the fire its light or takes it away; the light budget decides.</summary>
        internal void SetLit(bool lit)
        {
            if (lit == _lit)
            {
                return;
            }

            _lit = lit;
            Light.enabled = lit;
            if (!lit)
            {
                SetShadows(false);
                SetFlameHeight(1f);
            }

            UpdateEnabled();
        }

        internal void SetShadows(bool on)
        {
            LightShadows wanted = on ? LightShadows.Soft : LightShadows.None;
            if (Light.shadows != wanted)
            {
                Light.shadows = wanted;
            }
        }

        private void UpdateEnabled()
        {
            enabled = _lit;
        }

        // Two layers of noise: a slow breathing and a quick flutter; the light also shifts a
        // little, so the shadows it throws move like a fire's.
        private void Update()
        {
            float time = Time.time;
            float slow = Mathf.PerlinNoise(time * 1.3f, _seed);
            float fast = Mathf.PerlinNoise(time * 7.1f, _seed + 17.3f);
            float flutter = _profile.Flutter;
            float wave = 0.2f * slow + 0.16f * fast;
            float kept = Guttering(time);
            Light.intensity = _profile.Intensity * (1f - 0.28f * flutter + wave * flutter) * kept;
            Light.transform.localPosition = _lightHome + new Vector3(fast - 0.5f, slow * 0.6f - 0.3f, slow - 0.5f) * (0.06f * flutter);
        }

        // Ono's dread (Core.Dread) makes a fire burn low and gutter: the light sinks, with
        // sudden dips as if starved of air, and the flames shrink with it.
        private float Guttering(float time)
        {
            float dread = Dread.Value;
            if (dread <= 0.001f)
            {
                if (_guttering)
                {
                    SetFlameHeight(1f);
                }

                return 1f;
            }

            float gasp = Mathf.PerlinNoise(time * 2.3f, _seed + 41.7f);
            float dip = Mathf.Clamp01((0.42f - gasp) * 5f) * 0.5f * dread;
            float kept = Dread.FireLight(dread) * (1f - dip);
            SetFlameHeight(Mathf.Lerp(0.4f, 1f, kept));
            return kept;
        }

        private void SetFlameHeight(float height)
        {
            _guttering = height < 0.999f;
            if (Flames != null)
            {
                Flames.transform.localScale = new Vector3(Mathf.Lerp(1f, height, 0.5f), height, Mathf.Lerp(1f, height, 0.5f));
            }
        }
    }
}
