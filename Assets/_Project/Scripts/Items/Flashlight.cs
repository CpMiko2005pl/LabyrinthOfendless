using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    public sealed class Flashlight
    {
        private const double CellSeconds = 300;
        public double Remaining { get; private set; } = CellSeconds;
        public bool IsOn { get; private set; }

        public bool AddCell()
        {
            if (Remaining > 2 * CellSeconds) return false;
            Remaining += CellSeconds;
            return true;
        }

        public void Toggle() => IsOn = !IsOn && Remaining > 0;

        public void Restore(double seconds, bool on)
        {
            Remaining = System.Math.Max(0, seconds);
            IsOn = on && Remaining > 0;
        }

        public float Tick(float seconds)
        {
            if (!IsOn) return 0;
            Remaining = System.Math.Max(0, Remaining - seconds);
            if (Remaining <= 0)
            {
                IsOn = false;
                return 0;
            }
            if (Remaining > 45) return 1;
            float t = (float)Remaining;
            float flicker = Mathf.Sin(31 * t) + Mathf.Sin(17 * t);
            return Mathf.Lerp(flicker < -1.45f ? .08f : .65f, 1, t / 45);
        }

        // Keep the illumination on nearby surfaces bounded as the beam moves closer.
        public static float IntensityAt(float distance) => Mathf.Clamp(1.05f * distance * distance, 1.2f, 72f);

        public static Light Mount(Transform eye)
        {
            var beam = new GameObject("Flashlight").AddComponent<Light>();
            beam.enabled = false;
            beam.transform.SetParent(eye, false);
            beam.transform.localPosition = new Vector3(-.12f, -.08f, .08f);
            beam.type = LightType.Spot;
            beam.range = 26;
            beam.spotAngle = 52;
            beam.innerSpotAngle = 22;
            beam.color = new Color(.95f, .97f, 1);
            beam.shadows = LightShadows.Soft;
            beam.shadowNearPlane = .1f;
            return beam;
        }
    }
}
