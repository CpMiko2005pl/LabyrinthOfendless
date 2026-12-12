using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LabyrinthOfEndless.Sanity
{
    /// <summary>
    /// The picture sways slightly at low sanity: URP's own lens distortion breathes in two slow,
    /// out-of-step waves and the colour fringes a little at the edges. A global volume of its
    /// own above the image grade (<c>Environment.ImageGrade</c>, priority 10), holding only these
    /// two overrides, so it never fights the grade. Weight 0 while sane.
    /// </summary>
    public sealed class SanitySway
    {
        public const float Priority = 20f;

        /// <summary>Lens distortion at full strength, ± (URP's range is -1..1).</summary>
        public const float MaxDistortion = 0.12f;

        /// <summary>Chromatic aberration at full strength (URP's range is 0..1).</summary>
        public const float MaxFringe = 0.35f;

        private readonly GameObject _object;
        private readonly VolumeProfile _profile;
        private readonly Volume _volume;
        private readonly LensDistortion _distortion;
        private readonly ChromaticAberration _fringe;

        public SanitySway(Transform parent)
        {
            _object = new GameObject("SanitySway");
            _object.transform.SetParent(parent, false);
            // The player camera's volume mask is the Default layer.
            _object.layer = 0;

            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "SanitySway";
            _profile.hideFlags = HideFlags.HideAndDontSave;

            _distortion = _profile.Add<LensDistortion>();
            _distortion.intensity.overrideState = true;
            _distortion.intensity.value = 0f;
            _distortion.xMultiplier.overrideState = true;
            _distortion.yMultiplier.overrideState = true;
            _distortion.scale.overrideState = true;
            _distortion.scale.value = 1f;

            _fringe = _profile.Add<ChromaticAberration>();
            _fringe.intensity.overrideState = true;
            _fringe.intensity.value = 0f;

            _volume = _object.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = Priority;
            _volume.weight = 0f;
            _volume.sharedProfile = _profile;
        }

        /// <summary>Current lens distortion, for the log.</summary>
        public float Distortion => _distortion.intensity.value;

        /// <summary>Follows the sanity at <paramref name="time"/> (seconds, scaled game time so it stops in the pause).</summary>
        public void Apply(float sanity, float time)
        {
            float strength = SanityRules.Sway(sanity);
            _volume.weight = strength > 0.001f ? 1f : 0f;
            _distortion.intensity.value = SanityRules.SwayWave(strength, time, MaxDistortion);
            // The two axes drift apart slowly, so the picture swims rather than zooms.
            _distortion.xMultiplier.value = 0.75f + 0.25f * Mathf.Sin(time * 0.41f);
            _distortion.yMultiplier.value = 0.75f + 0.25f * Mathf.Sin(time * 0.29f + 2.1f);
            // A touch of zoom keeps the bent edges out of the picture.
            _distortion.scale.value = 1f + 0.5f * Mathf.Abs(_distortion.intensity.value);
            _fringe.intensity.value = MaxFringe * strength;
        }

        public void Dispose()
        {
            if (_profile != null)
            {
                Object.Destroy(_profile);
            }

            if (_object != null)
            {
                Object.Destroy(_object);
            }
        }
    }
}
