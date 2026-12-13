using LabyrinthOfEndless.Audio;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Shift
{
    /// <summary>
    /// The sound of the labyrinth rebuilding itself: the grinding of stone on stone
    /// (<c>shift_scrape_01</c>, CC0) from somewhere among the walls 25 to 45 m away, slowed
    /// down to a deep groan, coming more often and louder with the swells of the tremor, and a
    /// last pair of grinds when the walls move. Lives only through one warning.
    /// </summary>
    public sealed class ShiftRumble : MonoBehaviour
    {
        // Seconds into the warning at which stone grinds; the last ones fall on the strongest swell.
        private static readonly float[] s_times = { 0.6f, 3.2f, 4.1f, 8.4f, 9.6f, 11.2f, 15.8f, 17.2f, 18.3f, 19.1f };
        private static ShiftRumble s_current;

        private AudioConfig _config;
        private float _elapsed;
        private float _length;
        private int _next;
        private uint _random = 0x2545F491u;

        /// <summary>Starts the grinding of a warning that ends in <paramref name="seconds"/>.</summary>
        public static void Begin(float seconds)
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (s_current != null)
            {
                Destroy(s_current.gameObject);
            }

            s_current = new GameObject("Shift rumble").AddComponent<ShiftRumble>();
            s_current._length = Mathf.Max(1f, seconds);
            s_current._config = Resources.Load<AudioConfig>(AudioConfig.ResourcePath);
        }

        /// <summary>The walls have moved: one more pair of grinds, then silence.</summary>
        public static void Settle()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (s_current == null)
            {
                s_current = new GameObject("Shift rumble").AddComponent<ShiftRumble>();
                s_current._config = Resources.Load<AudioConfig>(AudioConfig.ResourcePath);
            }

            s_current.Grind(1f, 0.5f);
            s_current.Grind(0.9f, 0.62f);
            Destroy(s_current.gameObject, 1f);
            s_current = null;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float scale = _length / 20f;
            while (_next < s_times.Length && _elapsed >= s_times[_next] * scale)
            {
                float progress = s_times[_next] / 20f;
                Grind(Mathf.Lerp(0.45f, 1f, progress), Mathf.Lerp(0.72f, 0.55f, progress));
                _next++;
            }

            if (_next >= s_times.Length && _elapsed > _length + 6f)
            {
                Destroy(gameObject);
            }
        }

        private void Grind(float loudness, float pitch)
        {
            if (_config == null || _config.ShiftScrape == null)
            {
                return;
            }

            Camera camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            float angle = Next01() * Mathf.PI * 2f;
            float distance = Mathf.Lerp(25f, 45f, Next01());
            Vector3 position = camera.transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            position.y = camera.transform.position.y + 2f;
            float volume = _config.ShiftScrapeVolume * loudness * Mathf.Lerp(0.85f, 1.15f, Mathf.Clamp01(WorldTremor.Strength));
            OneShotAudio.PlayAt(_config.ShiftScrape, position, Mathf.Clamp01(volume), pitch * Mathf.Lerp(0.94f, 1.06f, Next01()), 110f, 6f);
        }

        private float Next01()
        {
            _random ^= _random << 13;
            _random ^= _random >> 17;
            _random ^= _random << 5;
            return (_random & 0xFFFFFF) / 16777216f;
        }

        private void OnDestroy()
        {
            if (s_current == this)
            {
                s_current = null;
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_current = null;
        }
    }
}
