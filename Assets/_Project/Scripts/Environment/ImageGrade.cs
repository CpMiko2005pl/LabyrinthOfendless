using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// The final image: a global post-processing Volume made from code. Filmic tonemapping,
    /// a cold and restrained grade, a little bloom for the Beacon and for fire, a vignette
    /// and film grain. The exposure and the saturation follow the time of day; everything
    /// else is fixed here.
    /// Warm colour is reserved for fire, so nothing in the grade leans warm.
    /// </summary>
    public sealed class ImageGrade : IDisposable
    {
        public const string ObjectName = "ImageGrade";

        /// <summary>Above the default Volumes of the project, below anything a later system adds on purpose.</summary>
        public const float Priority = 10f;

        // The grade.
        private const float Contrast = 15f;
        private const float Saturation = -5f;
        // In the dark the eye loses colour before it loses shape.
        private const float NightSaturation = -30f;
        private const float Temperature = 0f;
        private const float Tint = 0f;
        private static readonly Color s_colorFilter = Color.white;
        // A split of tones: the sky and the fog lean toward a cold blue, while the dark stone
        // and the moss are held at a neutral grey-green instead of taking the blue of the sky.
        private static readonly Vector4 s_shadows = new Vector4(1.03f, 1.02f, 0.96f, 0f);
        private static readonly Vector4 s_midtones = new Vector4(1f, 1f, 1f, 0f);
        private static readonly Vector4 s_highlights = new Vector4(0.95f, 0.99f, 1.05f, 0f);

        // Added to the exposure of the time of day: ACES darkens the middle of the range.
        private const float BaseExposure = 0.4f;

        // Bloom: only what is clearly brighter than the overcast sky.
        private const float BloomThreshold = 1.45f;
        private const float BloomIntensity = 0.3f;
        private const float BloomScatter = 0.62f;

        private const float VignetteIntensity = 0.27f;
        private const float VignetteSmoothness = 0.42f;

        private const float GrainIntensity = 0.3f;
        private const float GrainResponse = 0.75f;

        private readonly GameObject _object;
        private readonly VolumeProfile _profile;
        private readonly ColorAdjustments _colorAdjustments;

        public ImageGrade(Transform parent)
        {
            _object = new GameObject(ObjectName);
            _object.transform.SetParent(parent, false);
            // The player camera's volume mask is the Default layer.
            _object.layer = 0;

            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "LabyrinthImageGrade";
            _profile.hideFlags = HideFlags.HideAndDontSave;

            Tonemapping tonemapping = _profile.Add<Tonemapping>();
            Set(tonemapping.mode, TonemappingMode.ACES);

            _colorAdjustments = _profile.Add<ColorAdjustments>();
            Set(_colorAdjustments.postExposure, BaseExposure);
            Set(_colorAdjustments.contrast, Contrast);
            Set(_colorAdjustments.saturation, Saturation);
            Set(_colorAdjustments.colorFilter, s_colorFilter);

            WhiteBalance whiteBalance = _profile.Add<WhiteBalance>();
            Set(whiteBalance.temperature, Temperature);
            Set(whiteBalance.tint, Tint);

            ShadowsMidtonesHighlights tones = _profile.Add<ShadowsMidtonesHighlights>();
            Set(tones.shadows, s_shadows);
            Set(tones.midtones, s_midtones);
            Set(tones.highlights, s_highlights);

            Bloom bloom = _profile.Add<Bloom>();
            Set(bloom.threshold, BloomThreshold);
            Set(bloom.intensity, BloomIntensity);
            Set(bloom.scatter, BloomScatter);
            Set(bloom.highQualityFiltering, false);
            // Half the work of the Gaussian filter at 1440p, and the glow is soft either way.
            Set(bloom.filter, BloomFilterMode.Dual);
            Set(bloom.downscale, BloomDownscaleMode.Half);
            Set(bloom.maxIterations, 5);

            Vignette vignette = _profile.Add<Vignette>();
            Set(vignette.intensity, VignetteIntensity);
            Set(vignette.smoothness, VignetteSmoothness);
            Set(vignette.color, Color.black);

            FilmGrain grain = _profile.Add<FilmGrain>();
            Set(grain.type, FilmGrainLookup.Medium3);
            Set(grain.intensity, GrainIntensity);
            Set(grain.response, GrainResponse);

            Volume volume = _object.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = Priority;
            volume.weight = 1f;
            volume.sharedProfile = _profile;
        }

        /// <summary>Exposure of the final image, in stops.</summary>
        public float Exposure => _colorAdjustments.postExposure.value - BaseExposure;

        /// <summary>Follows the time of day: exposure in stops, darkness 0 (day) to 1 (deep night).</summary>
        public void Apply(float exposure, float darkness)
        {
            _colorAdjustments.postExposure.value = exposure + BaseExposure;
            // Squared: dawn and dusk keep their colour, only the real night loses it.
            darkness = Mathf.Clamp01(darkness);
            _colorAdjustments.saturation.value = Mathf.Lerp(Saturation, NightSaturation, darkness * darkness);
        }

        public void Dispose()
        {
            if (_object != null)
            {
                UnityEngine.Object.Destroy(_object);
            }

            if (_profile != null)
            {
                // The overrides are objects of their own and are not destroyed with the profile.
                for (int i = 0; i < _profile.components.Count; i++)
                {
                    UnityEngine.Object.Destroy(_profile.components[i]);
                }

                UnityEngine.Object.Destroy(_profile);
            }
        }

        private static void Set<T>(VolumeParameter<T> parameter, T value)
        {
            parameter.overrideState = true;
            parameter.value = value;
        }
    }
}
