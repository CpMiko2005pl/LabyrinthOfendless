using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Map;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Trade;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    [DisallowMultipleComponent]
    public sealed class InteractionAudio : MonoBehaviour
    {
        private AudioConfig _config;
        private PlayerCharacter _player;
        private AudioSource _localSource;
        private PlayerSupplies _supplies;
        private float _bleedTimer;
        private float _bleedSeverity;
        private float _sprintSeconds;
        private float _lowHealthBreathTimer;
        private bool _bleeding;

        public void Initialize(PlayerCharacter player, AudioConfig config)
        {
            _player = player;
            _config = config;
            _localSource = gameObject.AddComponent<AudioSource>();
            _localSource.playOnAwake = false;
            _localSource.spatialBlend = 0f;
            _localSource.dopplerLevel = 0f;
            _localSource.ignoreListenerPause = false;
            _bleedTimer = config.BloodDripInterval;
            PlayerThrowing.StoneThrown += PlayStoneThrow;
            ThrownStone.Impacted += PlayStoneImpact;
            HeldSketchbook.Opened += PlaySketchbookPage;
            HeldSketchbook.Closed += PlaySketchbookPage;
            HeldSketchbook.PageChanged += PlaySketchbookPage;
            Sketchbook.SegmentAdded += PlaySketchbookPencil;
            TraderField.NearSlot += PlayTraderWallKnock;
            TraderField.HandChanged += OnTraderHandChanged;
            TraderField.DealCompleted += PlayTraderCoinClink;
            BloodTrailSystem.WoundChanged += SetBleeding;
        }

        private void Start()
        {
            _supplies = GetComponent<PlayerSupplies>();
            if (_supplies != null)
            {
                _supplies.FlashlightToggled += PlayFlashlightClick;
                _supplies.BandageStarted += PlayBandageRustle;
            }

            if (_player != null && _player.Health != null)
            {
                _player.Health.Damaged += PlayPainGrunt;
            }
        }

        public void PlayStoneThrow()
        {
            PlayLocal(Pick(_config.StoneThrowWhooshes), _config.StoneThrowVolume);
        }

        public void PlayStoneImpact(Vector3 point, Collider surface, float speed)
        {
            float strength = ThrowModel.ImpactVolume(speed);
            if (strength <= 0.02f)
            {
                return;
            }

            AudioClip[] clips = _config.ThrownStoneImpacts(GroundSurfaces.At(point, surface));
            AudioClip clip = Pick(clips);
            if (clip == null)
            {
                return;
            }

            OneShotAudio.PlayAt(
                clip, point, _config.ThrownStoneImpactVolume * strength,
                Random.Range(0.96f, 1.04f), _config.ThrownStoneImpactDistance);
        }

        public void PlaySketchbookPage()
        {
            PlayLocal(Pick(_config.SketchbookPageFlips), _config.SketchbookPageVolume);
        }

        public void PlaySketchbookPencil()
        {
            PlayLocal(Pick(_config.SketchbookPencilWrites), _config.SketchbookPencilVolume);
        }

        public void PlayTraderWallKnock(Vector3 position)
        {
            PlayAt(_config.TraderWallKnock, position, _config.TraderWallKnockVolume);
        }

        public void PlayTraderCoinClink(Vector3 position)
        {
            PlayAt(_config.TraderCoinClink, position, _config.TraderCoinClinkVolume);
        }

        public void PlayTraderShutter(Vector3 position)
        {
            PlayAt(_config.TraderShutterSlide, position, _config.TraderShutterVolume);
        }

        public void SetBleeding(bool bleeding, float severity)
        {
            bool started = bleeding && !_bleeding;
            _bleeding = bleeding;
            _bleedSeverity = Mathf.Clamp01(severity);
            if (started)
            {
                _bleedTimer = _config.BloodDripInterval;
            }
        }

        private void Update()
        {
            if (_player == null || _player.Health.IsDead || Time.deltaTime <= 0f)
            {
                return;
            }

            float delta = Time.deltaTime;
            bool sprinting = _player.Motor != null && _player.Motor.IsSprinting;
            if (sprinting)
            {
                _sprintSeconds += delta;
            }
            else if (_sprintSeconds >= 6f)
            {
                PlayBreath();
                _sprintSeconds = 0f;
            }
            else
            {
                _sprintSeconds = 0f;
            }

            if (_player.Health.Normalized <= 0.3f)
            {
                _lowHealthBreathTimer -= delta;
                if (_lowHealthBreathTimer <= 0f)
                {
                    PlayBreath();
                    _lowHealthBreathTimer = 5f;
                }
            }
            else
            {
                _lowHealthBreathTimer = 0f;
            }

            if (!_bleeding)
            {
                return;
            }

            _bleedTimer -= delta;
            if (_bleedTimer > 0f) return;
            PlayAt(_config.BloodDrip, _player.transform.position,
                _config.BloodDripVolume * Mathf.Lerp(0.65f, 1f, _bleedSeverity), _config.BloodDripDistance);
            _bleedTimer = _config.BloodDripInterval;
        }

        private void PlayFlashlightClick() => PlayLocal(_config.FlashlightClick, _config.FlashlightClickVolume);

        private void PlayBandageRustle() => PlayLocal(_config.BandageRustle, _config.BandageRustleVolume);

        private void PlayPainGrunt(DamageInfo damage)
        {
            PlayLocal(Pick(_config.PainGrunts), _config.PainGruntVolume);
        }

        private void PlayBreath()
        {
            PlayLocal(Pick(_config.BreathingClips), _config.BreathingVolume);
        }

        private void PlayLocal(AudioClip clip, float volume)
        {
            if (clip == null || _localSource == null)
            {
                return;
            }

            _localSource.pitch = Random.Range(0.96f, 1.04f);
            _localSource.PlayOneShot(clip, volume);
        }

        private void PlayAt(AudioClip clip, Vector3 position, float volume, float maxDistance = -1f)
        {
            if (clip == null)
            {
                return;
            }

            OneShotAudio.PlayAt(clip, position, volume, Random.Range(0.96f, 1.04f),
                maxDistance > 0f ? maxDistance : _config.TraderSoundDistance);
        }

        private static AudioClip Pick(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            return clips[Random.Range(0, clips.Length)];
        }

        private void OnTraderHandChanged(Vector3 position, bool near)
        {
            PlayTraderShutter(position);
        }

        private void OnDestroy()
        {
            PlayerThrowing.StoneThrown -= PlayStoneThrow;
            ThrownStone.Impacted -= PlayStoneImpact;
            HeldSketchbook.Opened -= PlaySketchbookPage;
            HeldSketchbook.Closed -= PlaySketchbookPage;
            HeldSketchbook.PageChanged -= PlaySketchbookPage;
            Sketchbook.SegmentAdded -= PlaySketchbookPencil;
            TraderField.NearSlot -= PlayTraderWallKnock;
            TraderField.HandChanged -= OnTraderHandChanged;
            TraderField.DealCompleted -= PlayTraderCoinClink;
            BloodTrailSystem.WoundChanged -= SetBleeding;
            if (_supplies != null)
            {
                _supplies.FlashlightToggled -= PlayFlashlightClick;
                _supplies.BandageStarted -= PlayBandageRustle;
            }

            if (_player != null && _player.Health != null)
            {
                _player.Health.Damaged -= PlayPainGrunt;
            }
        }
    }
}
