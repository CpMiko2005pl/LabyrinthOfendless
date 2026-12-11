using System.Collections;
using UnityEngine;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>
    /// Plays the pistol's sounds from the clips in its config, on the view model's audio source.
    /// Magazine clips start early by their lead-in, so the sound lands when the magazine moves.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PistolAudio : MonoBehaviour
    {
        private PistolController _pistol;
        private PistolConfig _config;
        private AudioSource _source;

        public void Initialize(PistolController pistol)
        {
            _pistol = pistol;
            _config = pistol.Config;
            _source = pistol.ViewModel.AudioSource;

            _pistol.Fired += OnFired;
            _pistol.DryFired += OnDryFired;
            _pistol.ReloadStarted += OnReloadStarted;
            _pistol.SlideReleased += OnSlideReleased;
            _pistol.MeleeHit += OnMeleeHit;
        }

        private void OnFired(ShotResult shot) => PlayRandom(_config.ShotClips, _config.ShotVolume, 0.06f);

        private void OnDryFired() => PlayRandom(_config.DryFireClips, _config.HandlingVolume, 0.04f);

        private void OnSlideReleased() => Play(_config.SlideReleaseClip, _config.HandlingVolume, 0.03f);

        private void OnMeleeHit(Collider target) => PlayRandom(_config.MeleeHitClips, _config.HandlingVolume, 0.08f);

        private void OnReloadStarted()
        {
            float duration = _pistol.CurrentReloadDuration;
            StartCoroutine(PlayAfter(PistolController.MagazineOutAt * duration - _config.MagazineOutLeadIn, _config.MagazineOutClip));
            StartCoroutine(PlayAfter(PistolController.MagazineInAt * duration - _config.MagazineInLeadIn, _config.MagazineInClip));
        }

        private IEnumerator PlayAfter(float delay, AudioClip clip)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            Play(clip, _config.HandlingVolume, 0.03f);
        }

        private void PlayRandom(AudioClip[] clips, float volume, float pitchJitter)
        {
            if (clips != null && clips.Length > 0)
            {
                Play(clips[Random.Range(0, clips.Length)], volume, pitchJitter);
            }
        }

        private void Play(AudioClip clip, float volume, float pitchJitter)
        {
            if (clip == null || _source == null)
            {
                return;
            }

            _source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            _source.PlayOneShot(clip, volume);
        }

        private void OnDestroy()
        {
            if (_pistol != null)
            {
                _pistol.Fired -= OnFired;
                _pistol.DryFired -= OnDryFired;
                _pistol.ReloadStarted -= OnReloadStarted;
                _pistol.SlideReleased -= OnSlideReleased;
                _pistol.MeleeHit -= OnMeleeHit;
            }
        }
    }
}
