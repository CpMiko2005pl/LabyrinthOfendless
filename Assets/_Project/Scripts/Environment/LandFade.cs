using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// The atmosphere of the land the player is in, faded over <see cref="FadeSeconds"/> when
    /// they walk into another one, so the fog closes in behind the gate instead of snapping.
    /// A fade that starts while another runs goes on from the look of that moment.
    /// </summary>
    public sealed class LandFade
    {
        /// <summary>Seconds the change from one land's atmosphere to the next takes.</summary>
        public const float FadeSeconds = 20f;

        private LandAtmosphere _from;
        private LandAtmosphere _to;
        private float _progress = 1f;

        public LandFade(LandKind land)
        {
            Snap(land);
        }

        /// <summary>The land faded to (or toward).</summary>
        public LandKind Land { get; private set; }

        /// <summary>The blended atmosphere right now.</summary>
        public LandAtmosphere Current { get; private set; }

        /// <summary>Progress of the current fade, 0..1; 1 once the land's look has arrived.</summary>
        public float Progress => _progress;

        /// <summary>Puts the land's atmosphere in place at once, as at the start of a world.</summary>
        public void Snap(LandKind land)
        {
            Land = land;
            _from = _to = LandAtmospheres.Of(land);
            Current = _to;
            _progress = 1f;
        }

        /// <summary>Starts the fade toward a land. Asking for the land it already fades to changes nothing.</summary>
        public void MoveTo(LandKind land)
        {
            if (land == Land)
            {
                return;
            }

            Land = land;
            _from = Current;
            _to = LandAtmospheres.Of(land);
            _progress = 0f;
        }

        /// <summary>Moves the fade on by <paramref name="deltaTime"/> seconds.</summary>
        public void Advance(float deltaTime)
        {
            if (_progress >= 1f || deltaTime <= 0f)
            {
                return;
            }

            _progress = Mathf.Min(1f, _progress + deltaTime / FadeSeconds);
            float t = _progress * _progress * (3f - 2f * _progress);
            Current = LandAtmosphere.Lerp(_from, _to, t);
        }
    }
}
