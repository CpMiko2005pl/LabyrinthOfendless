using UnityEngine;

namespace LabyrinthOfEndless.UI
{
    /// <summary>
    /// How strongly the screen shows the player's wounds (DESIGN.md 4.5: health is shown by effects
    /// on the image, not by a bar). A dark red vignette thickens as health drops, flashes on every
    /// hit and beats like a heart when little health is left.
    /// </summary>
    public sealed class HealthFeedback
    {
        /// <summary>Above this share of health the screen is clean.</summary>
        public const float WoundsStartAt = 0.65f;

        /// <summary>Below this share of health the vignette beats like a heart.</summary>
        public const float LowHealth = 0.3f;

        private const float FullWoundsAt = 0.1f;
        private const float MaxWoundAlpha = 0.85f;
        private const float FlashPerHealthLost = 2.5f;
        private const float FlashDecayPerSecond = 1.5f;
        private const float FlashAlpha = 0.6f;
        private const float HeartRate = 1.1f;

        private float _time;

        /// <summary>0 to 1: the flash from recent hits, fading over a moment.</summary>
        public float Flash { get; private set; }

        /// <summary>0 to 1: opacity of the vignette right now.</summary>
        public float Alpha { get; private set; }

        public void OnDamage(float amount, float maxHealth)
        {
            Flash = Mathf.Min(1f, Flash + amount / Mathf.Max(1f, maxHealth) * FlashPerHealthLost);
        }

        public void Tick(float deltaTime, float healthShare)
        {
            _time += deltaTime;
            Flash = Mathf.Max(0f, Flash - FlashDecayPerSecond * deltaTime);

            float alpha = Mathf.InverseLerp(WoundsStartAt, FullWoundsAt, healthShare) * MaxWoundAlpha;
            if (healthShare > 0f && healthShare < LowHealth)
            {
                alpha *= 0.8f + 0.2f * Heartbeat(_time);
            }

            Alpha = Mathf.Clamp01(alpha + Flash * FlashAlpha);
        }

        // Two beats close together, then a pause: lub-dub.
        private static float Heartbeat(float time)
        {
            float phase = Mathf.Repeat(time * HeartRate, 1f);
            float lub = Mathf.Exp(-Mathf.Pow(phase / 0.06f, 2f));
            float dub = 0.6f * Mathf.Exp(-Mathf.Pow((phase - 0.22f) / 0.06f, 2f));
            return Mathf.Clamp01(lub + dub);
        }
    }
}
