using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>Cross-fades the environmental layers associated with the region's land.</summary>
    [DisallowMultipleComponent]
    public sealed class LandAmbience : MonoBehaviour
    {
        private const float LandCrossfadeSeconds = 20f;
        private const float LoopCrossfadeSeconds = 4f;

        private AudioConfig _config;
        private CrossfadeLoop _marshWildlife;
        private CrossfadeLoop _marshWater;
        private CrossfadeLoop _deadForestWind;
        private CrossfadeLoop _deadForestBranches;
        private CrossfadeLoop _deadForestLeaves;
        private StillAir _air;
        private CrossfadeLoop _airLoop;
        private float _windTrim;
        private float _windFrom;
        private float _windTo;
        private float _airWeight;
        private float _airFrom;
        private float _airTo;
        private Vector3 _weights;
        private Vector3 _blendFrom;
        private Vector3 _blendTo;
        private float _blendElapsed;
        private System.Random _random;

        public Vector3 Weights => _weights;

        // Both quiet lands mute outdoor sounds. Only Blade Mury keeps still air.
        public float OutdoorGain => Mathf.Clamp01(_weights.x + _weights.y + _weights.z);
        public float WindGain => OutdoorGain * _windTrim;

        // Leave room for soft ash and leaf steps. Keep the crossfade independent of bird calls.
        private static float WindTrim(LandKind land) =>
            land == LandKind.Popielisko || land == LandKind.DeadForest ? .52f : 1f;

        public bool AllowsBirdCalls => _blendTo != Vector3.zero;

        public static Vector3 WeightsFor(LandKind land)
        {
            switch (land)
            {
                case LandKind.Glebia:
                case LandKind.BladeMury:
                    return Vector3.zero;
                case LandKind.MistyMarshes:
                    return Vector3.up;
                case LandKind.DeadForest:
                    return Vector3.forward;
                default:
                    return Vector3.right;
            }
        }

        public static float StillAirWeightFor(LandKind land) => land == LandKind.BladeMury ? 1f : 0f;

        public static Vector3 BlendWeights(Vector3 from, Vector3 to, float progress)
        {
            return Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, progress));
        }

        public void Initialize(AudioConfig config, int seed, LandKind initialLand)
        {
            _config = config;
            _random = new System.Random(seed);
            _windTrim = WindTrim(initialLand);
            _weights = WeightsFor(initialLand);
            _blendFrom = _weights;
            _blendTo = _weights;
            _blendElapsed = LandCrossfadeSeconds;

            _marshWildlife = CreateLoop("MarshWildlifeLoop", config.MarshWildlifeLoop);
            _marshWater = CreateLoop("MarshWaterLoop", config.MarshWaterLoop);
            _deadForestWind = CreateLoop("DeadForestWindLoop", config.DeadForestWindLoop);
            _deadForestBranches = CreateLoop("DeadForestBranchesLoop", config.DeadForestBranchesLoop);
            _deadForestLeaves = CreateLoop("DeadForestLeavesLoop", config.DeadForestLeavesLoop);

            _airWeight = StillAirWeightFor(initialLand);
            PrepareAir(_airWeight);
            ApplyVolumes();
            WorldEvents.LandChanged += OnLandChanged;
        }

        private CrossfadeLoop CreateLoop(string objectName, AudioClip clip)
        {
            if (clip == null)
            {
                return null;
            }

            var loopObject = new GameObject(objectName);
            loopObject.transform.SetParent(transform, false);
            var loop = loopObject.AddComponent<CrossfadeLoop>();
            loop.Volume = 0f;
            loop.Play(clip, LoopCrossfadeSeconds, (float)_random.NextDouble() * clip.length);
            return loop;
        }

        private void Update()
        {
            if (_blendElapsed < LandCrossfadeSeconds)
            {
                _blendElapsed = Mathf.Min(LandCrossfadeSeconds, _blendElapsed + Time.unscaledDeltaTime);
                float progress = _blendElapsed / LandCrossfadeSeconds;
                _weights = BlendWeights(_blendFrom, _blendTo, progress);
                _windTrim = Mathf.SmoothStep(_windFrom, _windTo, progress);
                _airWeight = Mathf.SmoothStep(_airFrom, _airTo, progress);
            }

            ApplyVolumes();
        }

        private void PrepareAir(float weight)
        {
            if (weight <= 0f || _air != null) return;
            _air = Resources.Load<StillAir>("Audio/StillAir");
            if (_air != null) _airLoop = CreateLoop("StillAirLoop", _air.Loop);
        }

        private void ApplyVolumes()
        {
            if (_airLoop != null)
                _airLoop.Volume = _airWeight * _air.Volume * AmbienceMix.Gain;

            float wildlife = Dread.WildlifeVolume(Dread.Value);
            float roomGain = AmbienceMix.Gain;
            float forestGain = .38f * _weights.z * roomGain;
            if (_marshWildlife != null)
            {
                _marshWildlife.Volume = _weights.y * roomGain * _config.MarshWildlifeVolume * wildlife;
            }

            if (_marshWater != null)
            {
                _marshWater.Volume = _weights.y * roomGain * _config.MarshWaterVolume;
            }

            if (_deadForestWind != null)
            {
                _deadForestWind.Volume = forestGain * _config.DeadForestWindVolume;
            }

            if (_deadForestBranches != null)
            {
                _deadForestBranches.Volume = forestGain * _config.DeadForestBranchesVolume;
            }

            if (_deadForestLeaves != null)
            {
                _deadForestLeaves.Volume = forestGain * _config.DeadForestLeavesVolume;
            }
        }

        private void OnLandChanged(LandKind previous, LandKind now)
        {
            _blendFrom = _weights;
            _windFrom = _windTrim;
            _windTo = WindTrim(now);
            _airFrom = _airWeight;
            _airTo = StillAirWeightFor(now);
            PrepareAir(_airTo);
            _blendTo = WeightsFor(now);
            _blendElapsed = 0f;
        }

        private void OnDestroy()
        {
            WorldEvents.LandChanged -= OnLandChanged;
        }
    }
}
