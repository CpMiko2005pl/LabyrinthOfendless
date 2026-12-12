using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// A burning fire pit: flames, rising embers, a warm flickering light and the crackle of
    /// the fire. The prop system switches the light, the embers and the sound off beyond
    /// <see cref="PropSystem.FireRange"/> and gives a shadow only to the nearest fire.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PropFire : MonoBehaviour
    {
        /// <summary>Light colour of the fire.</summary>
        public static readonly Color LightColor = new Color(1f, 0.55f, 0.26f);

        public const float LightIntensity = 10f;
        public const float LightRange = 11f;

        /// <summary>How far the crackle carries, metres.</summary>
        public const float SoundRange = 25f;

        private float _seed;
        private Vector3 _lightHome;
        private bool _near;
        private bool _soundStarted;

        public Light Light { get; private set; }

        public ParticleSystem Embers { get; private set; }

        public MeshRenderer Flames { get; private set; }

        /// <summary>The object the crackle plays on.</summary>
        public GameObject SoundHost { get; private set; }

        public AudioClip Clip { get; private set; }

        /// <summary>True while the viewer is within range and the fire is fully alive.</summary>
        public bool IsNear => _near;

        internal void Initialize(Light light, ParticleSystem embers, MeshRenderer flames, GameObject soundHost, AudioClip clip, uint seed)
        {
            Light = light;
            Embers = embers;
            Flames = flames;
            SoundHost = soundHost;
            Clip = clip;
            _seed = (seed & 0xFFFF) / 655.36f;
            _lightHome = light.transform.localPosition;
            _near = true;
            SetNear(false);
        }

        /// <summary>
        /// Readies a fire taken from the pool for another fire pit: a flicker of its own, no
        /// shadows, and quiet until the viewer comes near.
        /// </summary>
        internal void Rebind(uint seed)
        {
            _seed = (seed & 0xFFFF) / 655.36f;
            SetShadows(false);
            _near = true;
            SetNear(false);
        }

        /// <summary>Switches the light, the embers and the sound on or off.</summary>
        internal void SetNear(bool near)
        {
            if (near == _near)
            {
                return;
            }

            _near = near;
            Light.enabled = near;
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
                    PropSounds.StartLoop(SoundHost, Clip, 2f, 0f, SoundRange, 0.9f);
                }
            }

            enabled = near;
        }

        internal void SetShadows(bool on)
        {
            LightShadows wanted = on ? LightShadows.Soft : LightShadows.None;
            if (Light.shadows != wanted)
            {
                Light.shadows = wanted;
            }
        }

        // Two layers of noise: a slow breathing and a quick flutter; the light also shifts a
        // little, so the shadows it throws move like a fire's.
        private void Update()
        {
            float time = Time.time;
            float slow = Mathf.PerlinNoise(time * 1.3f, _seed);
            float fast = Mathf.PerlinNoise(time * 7.1f, _seed + 17.3f);
            Light.intensity = LightIntensity * (0.72f + 0.2f * slow + 0.16f * fast);
            Light.transform.localPosition = _lightHome + new Vector3(fast - 0.5f, slow * 0.6f - 0.3f, slow - 0.5f) * 0.06f;
        }
    }
}
