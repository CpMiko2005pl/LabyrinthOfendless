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
        private Vector3 _weights;
        private Vector3 _blendFrom;
        private Vector3 _blendTo;
        private float _blendElapsed;
        private System.Random _random;

        public Vector3 Weights => _weights;

        public static Vector3 WeightsFor(LandKind land)
        {
            switch (land)
            {
                case LandKind.MistyMarshes:
                    return Vector3.up;
                case LandKind.DeadForest:
                    return Vector3.forward;
                default:
                    return Vector3.right;
            }
        }

        public static Vector3 BlendWeights(Vector3 from, Vector3 to, float progress)
        {
            return Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, progress));
        }

        public void Initialize(AudioConfig config, int seed, LandKind initialLand)
        {
            _config = config;
            _random = new System.Random(seed);
            _weights = WeightsFor(initialLand);
            _blendFrom = _weights;
            _blendTo = _weights;
            _blendElapsed = LandCrossfadeSeconds;

            _marshWildlife = CreateLoop("MarshWildlifeLoop", config.MarshWildlifeLoop);
            _marshWater = CreateLoop("MarshWaterLoop", config.MarshWaterLoop);
            _deadForestWind = CreateLoop("DeadForestWindLoop", config.DeadForestWindLoop);
            _deadForestBranches = CreateLoop("DeadForestBranchesLoop", config.DeadForestBranchesLoop);
            _deadForestLeaves = CreateLoop("DeadForestLeavesLoop", config.DeadForestLeavesLoop);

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
                _weights = BlendWeights(_blendFrom, _blendTo, _blendElapsed / LandCrossfadeSeconds);
            }

            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            float wildlife = Dread.WildlifeVolume(Dread.Value);
            float roomGain = AnomalyPresence.AmbienceGain;
            float chaseDuck = ChaseMusic.AmbienceGain(ChaseMusic.CurrentIntensity);
            if (_marshWildlife != null)
            {
                _marshWildlife.Volume = _weights.y * roomGain * _config.MarshWildlifeVolume * wildlife * chaseDuck;
            }

            if (_marshWater != null)
            {
                _marshWater.Volume = _weights.y * roomGain * _config.MarshWaterVolume * chaseDuck;
            }

            if (_deadForestWind != null)
            {
                _deadForestWind.Volume = _weights.z * roomGain * _config.DeadForestWindVolume * chaseDuck;
            }

            if (_deadForestBranches != null)
            {
                _deadForestBranches.Volume = _weights.z * roomGain * _config.DeadForestBranchesVolume * chaseDuck;
            }

            if (_deadForestLeaves != null)
            {
                _deadForestLeaves.Volume = _weights.z * roomGain * _config.DeadForestLeavesVolume * chaseDuck;
            }
        }

        private void OnLandChanged(LandKind previous, LandKind now)
        {
            _blendFrom = _weights;
            _blendTo = WeightsFor(now);
            _blendElapsed = 0f;
        }

        private void OnDestroy()
        {
            WorldEvents.LandChanged -= OnLandChanged;
        }
    }
}
