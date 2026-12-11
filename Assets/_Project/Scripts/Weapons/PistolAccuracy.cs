using UnityEngine;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>
    /// How far a shot may stray from the centre of the screen. Quick shots heat the pistol up,
    /// moving and jumping make it worse, aiming down the sights makes it better, and sprinting
    /// leaves the hands shaking for a few seconds: run or shoot.
    /// </summary>
    public sealed class PistolAccuracy
    {
        private readonly PistolConfig _config;

        public PistolAccuracy(PistolConfig config)
        {
            _config = config;
        }

        /// <summary>0 when cold, 1 after a burst of quick shots.</summary>
        public float Heat { get; private set; }

        /// <summary>0 with steady hands, 1 right after a long sprint.</summary>
        public float Tremor { get; private set; }

        public void Tick(float deltaTime, bool sprinting)
        {
            Heat = Mathf.Max(0f, Heat - _config.HeatDecayPerSecond * deltaTime);
            Tremor = sprinting
                ? Mathf.Min(1f, Tremor + deltaTime / _config.TremorBuildUp)
                : Mathf.Max(0f, Tremor - deltaTime / _config.TremorDuration);
        }

        public void OnShot()
        {
            Heat = Mathf.Min(1f, Heat + _config.HeatPerShot);
        }

        /// <summary>Spread cone half-angle in degrees.</summary>
        /// <param name="aim">0 from the hip, 1 down the sights.</param>
        /// <param name="moveFactor">Speed relative to walking speed.</param>
        public float Spread(float aim, float moveFactor, bool airborne)
        {
            float spread = Mathf.Lerp(_config.HipSpread, _config.AimSpread, aim);
            spread += Heat * _config.HeatSpread;
            spread += Mathf.Clamp01(moveFactor) * _config.MovingSpread * Mathf.Lerp(1f, 0.5f, aim);
            spread += Tremor * _config.TremorSpread;
            if (airborne)
            {
                spread += _config.AirborneSpread;
            }

            return spread;
        }

        /// <summary>
        /// Turns <paramref name="forward"/> by up to <paramref name="spreadDegrees"/>, evenly over
        /// the cone, using two random numbers <paramref name="u"/> and <paramref name="v"/> in [0, 1].
        /// </summary>
        public static Vector3 Deviate(Vector3 forward, Vector3 up, Vector3 right, float spreadDegrees, float u, float v)
        {
            float radius = spreadDegrees * Mathf.Sqrt(Mathf.Clamp01(u));
            float angle = Mathf.Clamp01(v) * 2f * Mathf.PI;
            Quaternion turn = Quaternion.AngleAxis(radius * Mathf.Cos(angle), up) * Quaternion.AngleAxis(radius * Mathf.Sin(angle), right);
            return turn * forward;
        }
    }
}
