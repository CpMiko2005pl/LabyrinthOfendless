using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Sanity
{
    /// <summary>
    /// Keeps the player's sanity (DESIGN 4.3): every frame it senses what the player is exposed
    /// to, moves the value along <see cref="SanityRules"/>, publishes it in <see cref="Core.Sanity"/>
    /// and plays the hallucinations below their thresholds. One per labyrinth scene; a new run
    /// starts clear-headed. Hallucinations never hurt and never make noise for the enemies.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SanityDirector : MonoBehaviour
    {
        public const string ObjectName = "SanityDirector";

        private SanitySenses _senses;
        private PhantomSounds _sounds;
        private PhantomFigure _figure;
        private SanitySway _sway;
        private float _value = 1f;
        private float _swayTime;
        private float _lastAnomalyStrength;
        private float? _forced;

        public static SanityDirector Instance { get; private set; }

        /// <summary>What the player was exposed to in the last frame.</summary>
        public SanityInputs Last { get; private set; }

        /// <summary>Bodies seen for the first time in this run.</summary>
        public int BodiesSeen { get; private set; }

        /// <summary>Creates the director for a world whose seed drives the hallucinations' dice.</summary>
        public static SanityDirector Create(int seed)
        {
            var host = new GameObject(ObjectName);
            var director = host.AddComponent<SanityDirector>();
            director._senses = new SanitySenses();
            director._sounds = new PhantomSounds(host.transform, seed ^ 0x5A17);
            director._figure = new PhantomFigure(seed ^ 0x0F16);
            director._sway = new SanitySway(host.transform);
            // A continued run starts where its save left the head (Scripts/Save); a new one clear.
            director._value = Core.Sanity.TakeStart();
            Core.Sanity.Publish(director._value);
            return director;
        }

        /// <summary>For tools and Play checks: holds sanity at <paramref name="value"/> (null lets it move again).</summary>
        public void Force(float? value)
        {
            _forced = value.HasValue ? Mathf.Clamp01(value.Value) : (float?)null;
            if (_forced.HasValue)
            {
                _value = _forced.Value;
            }
        }

        /// <summary>For tools: starts phantom steps and a whisper in the next frame (below their thresholds).</summary>
        public void TriggerAll()
        {
            _sounds.TriggerNow();
        }

        /// <summary>For tools: shows the figure at the edge of sight now; false if no place was found.</summary>
        public bool ShowFigureNow()
        {
            PlayerCharacter player = PlayerCharacter.Instance;
            return player != null && _figure.ShowNow(player.Camera);
        }

        /// <summary>One line of state, for the editor menu and test scripts.</summary>
        public string Describe()
        {
            SanityInputs i = Last;
            return $"sanity={_value:0.000} rate={SanityRules.Rate(i):+0.0000;-0.0000}/s forced={_forced.HasValue} " +
                   $"dark={i.Darkness:0.00} light={i.Light:0.00} dread={i.Dread:0.00} corpse={i.Corpse:0.00} fire={i.Fire:0.00} " +
                   $"hideout={i.InHideout} barred={i.Barred} bodies={BodiesSeen} steps={_sounds.StepSequences} whispers={_sounds.WhisperCount} " +
                   $"figures={_figure.Count} shown={_figure.Shown} lastVanish='{_figure.LastVanish}' sway={_sway.Distortion:+0.000;-0.000}";
        }

        private void Awake()
        {
            Instance = this;
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        private void OnDestroy()
        {
            WorldEvents.OriginShifted -= OnOriginShifted;
            _figure?.Dispose();
            _sway?.Dispose();
            if (Instance == this)
            {
                Instance = null;
                Core.Sanity.Reset();
            }
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return;
            }

            PlayerCharacter player = PlayerCharacter.Instance;
            if (player == null || player.Camera == null)
            {
                return;
            }

            if (player.Health != null && player.Health.IsDead)
            {
                _sounds.Silence();
                _figure.Hide("the player is dead");
                _sway.Apply(1f, _swayTime);
                return;
            }

            SanityInputs inputs = _senses.Sense(player, WorldEvents.Current, deltaTime);
            Last = inputs;
            int newBodies = _senses.TakeNewBodies();
            BodiesSeen += newBodies;
            // A brief jolt on crossing the threshold. Lingering does not stack it,
            // and stepping back and forth during the fade only pays the rising part.
            float rise = Mathf.Max(0f, AnomalyPresence.Strength - _lastAnomalyStrength);
            _lastAnomalyStrength = AnomalyPresence.Strength;
            if (_forced.HasValue)
            {
                _value = _forced.Value;
            }
            else
            {
                _value = SanityRules.Step(_value, inputs, deltaTime);
                _value = Mathf.Clamp01(_value - SanityRules.CorpseShock * newBodies - 0.02f * rise);
            }

            Core.Sanity.Publish(_value);

            _swayTime += deltaTime;
            _sway.Apply(_value, _swayTime);
            _sounds.Tick(deltaTime, _value, player.transform);
            _figure.Tick(deltaTime, _value, player.Camera);
        }

        private void OnOriginShifted(Vector3 offset)
        {
            _figure?.Shift(offset);
        }
    }
}
