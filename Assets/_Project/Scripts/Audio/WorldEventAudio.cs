using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    public static class WorldEventAudio
    {
        private static AudioConfig s_config;

        public static void PlayGateSlamAt(Vector3 position)
        {
            AudioConfig config = GetConfig();
            if (config != null)
            {
                Play(config.GateSlam, position, config.GateSlamVolume, config.WorldEventDistance, "gate slam");
            }
        }

        public static void PlayShiftScrapeAt(Vector3 position)
        {
            AudioConfig config = GetConfig();
            if (config != null)
            {
                Play(config.ShiftScrape, position, config.ShiftScrapeVolume, config.WorldEventDistance, "shift scrape");
            }
        }

        private static AudioConfig GetConfig()
        {
            if (s_config != null)
            {
                return s_config;
            }

            s_config = Resources.Load<AudioConfig>(AudioConfig.ResourcePath);
            if (s_config == null)
            {
                Debug.LogError($"[Audio] Missing Resources/{AudioConfig.ResourcePath} for world event sounds.");
            }

            return s_config;
        }

        private static void Play(AudioClip clip, Vector3 position, float volume, float distance, string cue)
        {
            if (clip == null)
            {
                Debug.LogError($"[Audio] Missing configured {cue} sound.");
                return;
            }

            OneShotAudio.PlayAt(clip, position, volume, 1f, distance);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_config = null;
        }
    }
}
