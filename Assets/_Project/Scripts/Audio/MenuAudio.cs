using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Notes;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>Short, non-spatial sounds for menus and journal navigation.</summary>
    public static class MenuAudio
    {
        private const string ObjectName = "MenuAudio";
        private static AudioConfig s_config;
        private static AudioSource s_source;

        public static void Initialize(AudioConfig config)
        {
            s_config = config;
            GameObject root = GameObject.Find(ObjectName);
            if (root == null)
            {
                root = new GameObject(ObjectName);
                Object.DontDestroyOnLoad(root);
            }

            s_source = root.GetComponent<AudioSource>();
            if (s_source == null)
            {
                s_source = root.AddComponent<AudioSource>();
            }

            s_source.playOnAwake = false;
            s_source.spatialBlend = 0f;
            s_source.ignoreListenerPause = true;
            JournalReader.Opened -= PlayJournalPage;
            JournalReader.Opened += PlayJournalPage;
            JournalReader.Closed -= PlayJournalPage;
            JournalReader.Closed += PlayJournalPage;
            JournalReader.PageTurned -= PlayJournalPage;
            JournalReader.PageTurned += PlayJournalPage;
            UiSounds.Played -= OnUiSound;
            UiSounds.Played += OnUiSound;
        }

        // The menus cannot call this class (UI → Audio would close an assembly cycle through
        // Map and Save), so they raise Core.UiSounds and the sounds are picked here.
        private static void OnUiSound(UiSound sound)
        {
            switch (sound)
            {
                case UiSound.Hover:
                    PlayHover();
                    break;
                case UiSound.Click:
                    PlayClick();
                    break;
                case UiSound.PauseOpen:
                    PlayPauseOpen();
                    break;
                case UiSound.PauseClose:
                    PlayPauseClose();
                    break;
                case UiSound.Death:
                    PlayDeath();
                    break;
                case UiSound.NewAttempt:
                    PlayNewAttempt();
                    break;
            }
        }

        public static void PlayHover()
        {
            Play(First(s_config != null ? s_config.SketchbookPencilWrites : null), 0.08f);
        }

        public static void PlayClick()
        {
            Play(s_config != null ? s_config.TraderCoinClink : null, 0.12f);
        }

        public static void PlayPauseOpen()
        {
            Play(First(s_config != null ? s_config.SketchbookPageFlips : null), 0.18f);
        }

        public static void PlayPauseClose()
        {
            AudioClip[] clips = s_config != null ? s_config.SketchbookPageFlips : null;
            Play(clips != null && clips.Length > 1 ? clips[1] : First(clips), 0.14f);
        }

        public static void PlayDeath()
        {
            Play(First(s_config != null ? s_config.LandingClips : null), 0.35f);
        }

        public static void PlayNewAttempt()
        {
            Play(s_config != null ? s_config.DuskBell : null, 0.28f);
        }

        // Opening, closing and turning a journal page: one sheet of paper, like the sketchbook's.
        private static void PlayJournalPage()
        {
            AudioClip[] clips = s_config != null ? s_config.SketchbookPageFlips : null;
            Play(clips != null && clips.Length > 0 ? clips[Random.Range(0, clips.Length)] : null, 0.16f);
        }

        private static AudioClip First(AudioClip[] clips)
        {
            return clips != null && clips.Length > 0 ? clips[0] : null;
        }

        private static void Play(AudioClip clip, float volume)
        {
            if (clip == null || s_source == null)
            {
                return;
            }

            s_source.pitch = Random.Range(0.97f, 1.03f);
            s_source.PlayOneShot(clip, volume);
        }
    }
}
