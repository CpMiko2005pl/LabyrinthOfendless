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
        private float _breathCooldown;
        private AudioSource _breath;
        private float _breathRemaining;
        private bool _bleeding;
        private float _breathGain;
        private float _nextQuietBreath;
        private float _breathWallGain = 1f;

        public void Initialize(PlayerCharacter player, AudioConfig config)
        {
            _player = player;
            _config = config;
            _localSource = gameObject.AddComponent<AudioSource>();
            _localSource.playOnAwake = false;
            if (!player.IsLocal) RegionalClips.Spatial(_localSource, 12f);
            else _localSource.spatialBlend = 0f;
            _localSource.dopplerLevel = 0f;
            _localSource.ignoreListenerPause = false;
            _breath = gameObject.AddComponent<AudioSource>();
            _breath.playOnAwake = false;
            RegionalClips.Spatial(_breath, 7f);
            _bleedTimer = config.BloodDripInterval;
            if (!player.IsLocal) return;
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
            if (_player == null || _player.Health.IsDead)
            {
                if (_breathRemaining > 0f) _breath.Stop();
                _breathRemaining = 0f;
                return;
            }
            if (Time.deltaTime <= 0f)
            {
                return;
            }

            float delta = Time.deltaTime;
            bool sprinting = _player.Motor != null && _player.Motor.IsSprinting;
            bool recovering = !sprinting && _sprintSeconds > 6f;
            _sprintSeconds = sprinting ? _sprintSeconds + delta : 0f;
            _breathCooldown -= delta;
            if (recovering || (_player.Health.Normalized <= 0.3f && _breathCooldown <= 0f))
            {
                PlayBreath();
                _breathCooldown = 5f;
            }

            if (_breathRemaining <= 0f && !sprinting && _breathCooldown <= 0f && Time.time >= _nextQuietBreath
                && WantsQuietBreath())
            {
                _breath.clip = RegionalClips.Pick("breath");
                _breathGain = .036f;
                _breathWallGain = RegionalClips.WallGain(transform.position);
                _breath.volume = _breathGain * _breathWallGain;
                _breathRemaining = _breath.clip.length;
                _nextQuietBreath = Time.time + _breathRemaining + Random.Range(.2f, .75f);
                _breath.Play();
            }

            if (_breathRemaining > 0f)
            {
                _breathRemaining = Mathf.Max(0f, _breathRemaining - delta);
                _breath.volume = _breathGain * _breathWallGain * Mathf.Clamp01(_breathRemaining / 0.4f);
                if (_breathRemaining <= 0f) _breath.Stop();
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

        private bool WantsQuietBreath()
        {
            _nextQuietBreath = Time.time + .5f;
            return RegionalClips.LandAt(transform.position) == LandKind.BladeMury;
        }

        private void PlayFlashlightClick() => PlayLocal(_config.FlashlightClick, _config.FlashlightClickVolume);

        private void PlayBandageRustle() => PlayLocal(_config.BandageRustle, _config.BandageRustleVolume);

        private void PlayPainGrunt(DamageInfo damage)
        {
            PlayLocal(Pick(_config.PainGrunts), _config.PainGruntVolume);
        }

        private void PlayBreath()
        {
            // Even the longest recording (48 s) gets just one short phrase per trigger.
            if (_breathRemaining > 0f && _breathGain == _config.BreathingVolume) return;
            AudioClip clip = Pick(_config.BreathingClips);
            if (clip == null) return;
            _breathRemaining = Mathf.Min(3.2f, clip.length);
            _breath.clip = clip;
            _breathGain = _config.BreathingVolume;
            _breathWallGain = RegionalClips.WallGain(transform.position);
            _breath.volume = _breathGain * _breathWallGain;
            _breath.Play();
        }

        private void PlayLocal(AudioClip clip, float volume)
        {
            if (clip == null || _localSource == null)
            {
                return;
            }

            _localSource.pitch = Random.Range(0.96f, 1.04f);
            _localSource.PlayOneShot(clip, volume * (_player.IsLocal ? 1f : RegionalClips.WallGain(transform.position)));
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
