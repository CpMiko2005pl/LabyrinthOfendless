using System;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>Adds a low drone as dread rises and a heartbeat only at close dread.</summary>
    [DisallowMultipleComponent]
    public sealed class DreadAudio : MonoBehaviour
    {
        private const float HeartbeatThreshold = 0.6f;
        private const float LoopCrossfadeSeconds = 4f;

        private AudioConfig _config;
        private CrossfadeLoop _drone;
        private CrossfadeLoop _heartbeat;
        private System.Random _random;

        public static float DroneGain(float dread)
        {
            return Mathf.Clamp01(dread);
        }

        public static float HeartbeatGain(float dread)
        {
            return HeartbeatGain(dread, 0f);
        }

        public static float HeartbeatGain(float dread, float chaseIntensity)
        {
            return Mathf.Max(
                Mathf.InverseLerp(HeartbeatThreshold, 1f, Mathf.Clamp01(dread)),
                Mathf.Clamp01(chaseIntensity));
        }

        public void Initialize(AudioConfig config, int seed)
        {
            _config = config;
            _random = new System.Random(seed);
            _drone = CreateLoop("DreadDroneLoop", config.DreadDroneLoop);
            _heartbeat = CreateLoop("HeartbeatLoop", config.HeartbeatLoop);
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
            float dread = Dread.Value;
            if (_drone != null)
            {
                _drone.Volume = DroneGain(dread) * _config.DreadDroneVolume;
            }

            if (_heartbeat != null)
            {
                _heartbeat.Volume = HeartbeatGain(dread, ChaseMusic.CurrentIntensity) * _config.HeartbeatVolume;
            }
        }
    }
}
