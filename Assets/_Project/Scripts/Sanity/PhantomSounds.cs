using LabyrinthOfEndless.Audio;
using UnityEngine;

namespace LabyrinthOfEndless.Sanity
{
    /// <summary>
    /// Sounds that are not there: a few slow steps somewhere behind the player, drawing a little
    /// nearer and stopping, and muffled breath close behind them. They borrow the game's own
    /// footsteps and breathing recordings and are only heard: they never make noise for the
    /// enemies (<c>Noise.Emit</c>) and never touch the player. Positions are kept relative to
    /// the player, so a shift of the world origin cannot strand them.
    /// </summary>
    public sealed class PhantomSounds
    {
        // Steps: slow walking pace, from 7..13 m away, mostly behind the player.
        private const float StepIntervalMin = 0.52f;
        private const float StepIntervalMax = 0.68f;
        private const float StepDistanceMin = 7f;
        private const float StepDistanceMax = 13f;
        private const float StepApproach = 0.45f;
        private const int StepsMin = 3;
        private const int StepsMax = 7;
        private const float BehindSpread = 80f;
        private const float StepsShortest = 18f;
        private const float StepsLongest = 75f;
        private const float StepPitchJitter = 0.06f;

        // Whispers: a stretch of breath 1.5..3 m behind, muffled, faded in and out.
        private const float WhisperShortest = 28f;
        private const float WhisperLongest = 95f;
        private const float WhisperLengthMin = 2.2f;
        private const float WhisperLengthMax = 3.6f;
        private const float WhisperFadeIn = 0.7f;
        private const float WhisperFadeOut = 0.9f;
        private const float WhisperDistanceMin = 1.5f;
        private const float WhisperDistanceMax = 3f;
        private const float WhisperCutoff = 1500f;
        private const float WhisperHeight = 1.55f;

        private readonly System.Random _random;
        private readonly AudioConfig _config;
        private readonly FootstepBank _bank;
        private readonly SanityLook _look;
        private readonly AudioSource _whisper;

        private float _nextSteps = float.PositiveInfinity;
        private int _stepsLeft;
        private float _stepTimer;
        private float _stepBearing;
        private float _stepDistance;
        private float _stepDrift;

        private float _nextWhisper = float.PositiveInfinity;
        private float _whisperTime;
        private float _whisperLength;
        private float _whisperBearing;
        private float _whisperDistance;

        /// <summary>Phantom step sequences heard since the run began.</summary>
        public int StepSequences { get; private set; }

        /// <summary>Whispers heard since the run began.</summary>
        public int WhisperCount { get; private set; }

        /// <summary>True while a phantom is being heard.</summary>
        public bool Playing => _stepsLeft > 0 || _whisper.isPlaying;

        public PhantomSounds(Transform parent, int seed)
        {
            _random = new System.Random(seed);
            _config = AudioBootstrap.LoadConfig();
            _bank = new FootstepBank(_config);
            _look = Resources.Load<SanityLook>(SanityLook.ResourcePath);

            var voice = new GameObject("PhantomWhisper");
            voice.transform.SetParent(parent, false);
            _whisper = voice.AddComponent<AudioSource>();
            _whisper.playOnAwake = false;
            _whisper.loop = false;
            _whisper.spatialBlend = 1f;
            _whisper.rolloffMode = AudioRolloffMode.Linear;
            _whisper.minDistance = 1f;
            _whisper.maxDistance = 12f;
            _whisper.dopplerLevel = 0f;
            var muffle = voice.AddComponent<AudioLowPassFilter>();
            muffle.cutoffFrequency = WhisperCutoff;
        }

        /// <summary>One frame: schedules and plays the phantoms for a sanity of <paramref name="sanity"/>.</summary>
        public void Tick(float deltaTime, float sanity, Transform player)
        {
            TickSteps(deltaTime, SanityRules.PhantomSteps(sanity), player);
            TickWhisper(deltaTime, SanityRules.Whispers(sanity), player);
        }

        /// <summary>For tools: the next frame starts a step sequence and a whisper, if sanity is below their thresholds.</summary>
        public void TriggerNow()
        {
            _nextSteps = 0f;
            _nextWhisper = 0f;
        }

        /// <summary>Stops everything at once, e.g. when the player dies.</summary>
        public void Silence()
        {
            _stepsLeft = 0;
            if (_whisper != null)
            {
                _whisper.Stop();
            }
        }

        private void TickSteps(float deltaTime, float strength, Transform player)
        {
            if (_stepsLeft > 0)
            {
                _stepTimer -= deltaTime;
                if (_stepTimer <= 0f)
                {
                    PlayStep(player);
                }

                return;
            }

            _nextSteps = Countdown(_nextSteps, deltaTime, strength, StepsShortest, StepsLongest);
            if (_nextSteps > 0f)
            {
                return;
            }

            _nextSteps = float.PositiveInfinity;
            StepSequences++;
            _stepsLeft = StepsMin + _random.Next(StepsMax - StepsMin + 1);
            _stepBearing = player.eulerAngles.y + 180f + Range(-BehindSpread, BehindSpread);
            _stepDistance = Range(StepDistanceMin, StepDistanceMax);
            _stepDrift = Range(-4f, 4f);
            _stepTimer = 0f;
        }

        private void PlayStep(Transform player)
        {
            _stepsLeft--;
            _stepTimer = Range(StepIntervalMin, StepIntervalMax);
            Vector3 position = player.position + Quaternion.Euler(0f, _stepBearing, 0f) * Vector3.forward * _stepDistance;
            _stepDistance = Mathf.Max(StepDistanceMin * 0.6f, _stepDistance - StepApproach);
            _stepBearing += _stepDrift;

            GroundSurface surface = GroundSurfaces.At(position, null);
            AudioClip clip = _bank.Pick(surface);
            if (clip == null)
            {
                return;
            }

            float volume = _config.EnemyStepVolume * _bank.Volume(surface) * (_look != null ? _look.StepVolume : 0.85f);
            float pitch = 1f + Range(-StepPitchJitter, StepPitchJitter);
            OneShotAudio.PlayAt(clip, position, volume, pitch, _config.EnemyStepDistance);
        }

        private void TickWhisper(float deltaTime, float strength, Transform player)
        {
            if (_whisper.isPlaying)
            {
                _whisperTime += deltaTime;
                _whisper.transform.position = WhisperPosition(player);
                float fadeIn = Mathf.Clamp01(_whisperTime / WhisperFadeIn);
                float fadeOut = Mathf.Clamp01((_whisperLength - _whisperTime) / WhisperFadeOut);
                float peak = _look != null ? _look.WhisperVolume : 0f;
                _whisper.volume = peak * Mathf.Min(fadeIn, fadeOut);
                if (_whisperTime >= _whisperLength)
                {
                    _whisper.Stop();
                }

                return;
            }

            _nextWhisper = Countdown(_nextWhisper, deltaTime, strength, WhisperShortest, WhisperLongest);
            if (_nextWhisper > 0f)
            {
                return;
            }

            _nextWhisper = float.PositiveInfinity;
            AudioClip clip = PickWhisper();
            if (clip == null)
            {
                return;
            }

            WhisperCount++;
            _whisperLength = Mathf.Min(Range(WhisperLengthMin, WhisperLengthMax), clip.length);
            _whisperTime = 0f;
            _whisperBearing = Range(110f, 250f);
            _whisperDistance = Range(WhisperDistanceMin, WhisperDistanceMax);
            _whisper.clip = clip;
            _whisper.pitch = Range(0.84f, 0.94f);
            _whisper.volume = 0f;
            _whisper.transform.position = WhisperPosition(player);
            _whisper.time = Range(0f, Mathf.Max(0f, clip.length - _whisperLength * _whisper.pitch - 0.1f));
            _whisper.Play();
        }

        // Behind the player's shoulder, turning with them, so it is always just out of sight.
        private Vector3 WhisperPosition(Transform player)
        {
            Quaternion bearing = Quaternion.Euler(0f, player.eulerAngles.y + _whisperBearing, 0f);
            return player.position + Vector3.up * WhisperHeight + bearing * Vector3.forward * _whisperDistance;
        }

        private AudioClip PickWhisper()
        {
            if (_look == null || _look.Whispers.Length == 0)
            {
                return null;
            }

            return _look.Whispers[_random.Next(_look.Whispers.Length)];
        }

        // Counts down to the next phantom; a countdown starts only once sanity is below the threshold
        // and is dropped when it climbs back above.
        private float Countdown(float left, float deltaTime, float strength, float shortest, float longest)
        {
            if (strength <= 0f)
            {
                return float.PositiveInfinity;
            }

            if (float.IsPositiveInfinity(left))
            {
                return SanityRules.Interval(strength, shortest, longest, (float)_random.NextDouble());
            }

            return left - deltaTime;
        }

        private float Range(float min, float max)
        {
            return min + (float)_random.NextDouble() * (max - min);
        }
    }
}
