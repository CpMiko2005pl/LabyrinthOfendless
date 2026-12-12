using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>Rings once when the world clock reaches dusk, from the direction of the Beacon.</summary>
    [DisallowMultipleComponent]
    public sealed class DuskBellAudio : MonoBehaviour
    {
        private const float DuskTime = 0.8f;
        private const float SourceDistance = 240f;
        private const float MaxDistance = 900f;

        private AudioClip _bell;
        private float _volume;
        private Vector3 _beaconDirection;
        private float _previousTime;

        public static bool CrossedDusk(float previousTime, float currentTime)
        {
            return previousTime < DuskTime && currentTime >= DuskTime;
        }

        public void Initialize(AudioConfig config, Vector3 beaconDirection)
        {
            _bell = config.DuskBell;
            _volume = config.DuskBellVolume;
            beaconDirection.y = 0f;
            _beaconDirection = beaconDirection.sqrMagnitude > 1e-6f
                ? beaconDirection.normalized
                : Vector3.forward;
            _previousTime = Atmosphere.TimeOfDay;
        }

        private void Update()
        {
            float currentTime = Atmosphere.TimeOfDay;
            if (CrossedDusk(_previousTime, currentTime) && _bell != null)
            {
                Camera listener = Camera.main;
                if (listener != null)
                {
                    Vector3 position = listener.transform.position + _beaconDirection * SourceDistance;
                    OneShotAudio.PlayAt(_bell, position, _volume, 1f, MaxDistance);
                }
            }

            _previousTime = currentTime;
        }
    }
}
