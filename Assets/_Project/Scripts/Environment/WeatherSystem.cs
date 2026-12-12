using System.Globalization;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// The weather of the labyrinth (DESIGN 3.6). It changes on its own every few minutes
    /// (<see cref="WeatherSchedule"/>) and drives everything that follows from it: the rain
    /// around the camera, the wetness of the stone and the puddles (<c>WorldWetness</c>), the
    /// wind (<c>WorldWind</c>), lightning and thunder, the smoke of fires, and the sound of it
    /// all. <see cref="AtmosphereSystem"/> adds it to its own object and reads <see cref="Look"/>
    /// and the flash to shade the sky, the light and the fog. Gameplay reads the weather and
    /// asks for another one through <see cref="Atmosphere"/>.
    /// </summary>
    [DefaultExecutionOrder(-210)]
    [DisallowMultipleComponent]
    public sealed class WeatherSystem : MonoBehaviour
    {
        /// <summary>Colour of a lightning flash: a cold, slightly violet white.</summary>
        public static readonly Color FlashColor = new Color(0.80f, 0.84f, 1.00f);

        private const int MaxPendingThunder = 4;

        // A roof closer than this above the eye counts as shelter (a hideout, a gate arch).
        private const float ShelterRoofDistance = 6f;

        private readonly float[] _thunderIn = new float[MaxPendingThunder];
        private readonly float[] _thunderDistance = new float[MaxPendingThunder];
        private readonly Vector3[] _thunderDirection = new Vector3[MaxPendingThunder];

        private WeatherSchedule _schedule;
        private WeatherRandom _random;
        private float _wetness = WeatherModel.StartWetness;
        private float _untilStrike = float.PositiveInfinity;
        private LightningStrike _strike;
        private float _strikeAge = -1f;
        private float _shelter;

        private RainOcclusion _occlusion;
        private RainRenderer _rain;
        private LeafFallRenderer _leaves;
        private LeafFallRenderer _ash;
        private SmokeSystem _smoke;
        private WeatherAudio _audio;

        /// <summary>The running weather, or null.</summary>
        public static WeatherSystem Instance { get; private set; }

        /// <summary>The blended look of the weather right now.</summary>
        public WeatherLook Look => _schedule != null ? _schedule.Look : WeatherModel.LookOf(Atmosphere.WeatherPreset.Overcast);

        /// <summary>The weather the sky is in or moving toward.</summary>
        public Atmosphere.WeatherPreset Target => _schedule != null ? _schedule.Target : Atmosphere.WeatherPreset.Overcast;

        /// <summary>Which weather tends to follow in the land the player is in; set by the atmosphere.</summary>
        /// <summary>The land's multiplier of the wind (LandAtmosphere.WindScale), set by the atmosphere every frame.</summary>
        public float LandWind { get; set; } = 1f;

        /// <summary>The land's multiplier of the wetness (LandAtmosphere.WetnessScale), set by the atmosphere every frame.</summary>
        public float LandWetness { get; set; } = 1f;

        /// <summary>Share of the dry leaves that fall in the land the camera is in (AtmosphereSystem fades it with the land).</summary>
        public float LandLeaves { get; set; }

        /// <summary>Share of the ash flakes that fall in the land the camera is in (Popielisko; faded like the leaves).</summary>
        public float LandAsh { get; set; }

        /// <summary>Falling leaves drawn in the last frame.</summary>
        public int VisibleLeaves => _leaves != null ? _leaves.VisibleLeaves : 0;

        /// <summary>Falling ash flakes drawn in the last frame.</summary>
        public int VisibleAsh => _ash != null ? _ash.VisibleLeaves : 0;

        public WeatherBias Bias
        {
            get => _schedule != null ? _schedule.Bias : WeatherBias.None;
            set
            {
                if (_schedule != null)
                {
                    _schedule.Bias = value;
                }
            }
        }

        /// <summary>Wetness of the world, 0..1, as handed to <c>WorldWetness</c>.</summary>
        public float Wetness => _wetness;

        /// <summary>Brightness of the lightning flash right now, 0..1.</summary>
        public float Flash { get; private set; }

        /// <summary>Unit vector toward the last flash.</summary>
        public Vector3 FlashDirection { get; private set; } = Vector3.up;

        /// <summary>0 under open sky, 1 under a roof.</summary>
        public float Shelter => _shelter;

        /// <summary>Strikes since the weather started.</summary>
        public int Strikes { get; private set; }

        /// <summary>One line with the numbers that matter, for tuning and for checks without a screenshot.</summary>
        public string Describe()
        {
            WeatherLook look = Look;
            return string.Format(CultureInfo.InvariantCulture,
                "weather={0} changing={1} blend={2:F2} next in {3:F0} s rain={4:F2} storm={5:F2} fog x{6:F2} heavy={7:F2} wind={8:F2} wetness={9:F2} strikes={10} flash={11:F2} thunder={12:F2} shelter={13:F2} drops={14} columns={15} plumes={16}",
                Target, _schedule.IsChanging, _schedule.Blend, _schedule.HoldLeft, look.Rain, look.Storm, look.Fog, look.Heaviness,
                look.Wind, _wetness, Strikes, Flash, _audio != null ? _audio.ThunderLoudness : 0f, _shelter,
                _rain != null ? _rain.VisibleDrops : 0, _smoke != null ? _smoke.ColumnsDrawn : 0, _smoke != null ? _smoke.PlumesDrawn : 0);
        }

        /// <summary>
        /// Jumps straight to <paramref name="preset"/>, without the minute of change and with the
        /// stone already as wet as that weather leaves it. For tools, screenshots and measurements;
        /// gameplay asks through <see cref="Atmosphere.RequestWeather"/>.
        /// </summary>
        public void SetNow(Atmosphere.WeatherPreset preset)
        {
            _schedule.Request(preset);
            _schedule.FinishChange();
            WeatherLook look = _schedule.Look;
            _wetness = look.Rain > 0.01f ? WeatherModel.SoakedWetness(look.Rain) : look.DryWetness;
            WorldWetness.Value = _wetness * LandWetness;
        }

        /// <summary>Lightning strikes now, <paramref name="distance"/> metres away in a random direction.</summary>
        public void StrikeNow(float distance)
        {
            LightningStrike strike = LightningModel.Create(ref _random, 1f);
            float elevation = Mathf.Asin(Mathf.Clamp(strike.Direction.y, -1f, 1f));
            strike.Distance = Mathf.Max(50f, distance);
            strike.Brightness = Mathf.Clamp(1.2f - strike.Distance / 5000f, 0.3f, 1f);
            float azimuth = Mathf.Atan2(strike.Direction.x, strike.Direction.z);
            float near = Mathf.Lerp(48f, 12f, Mathf.InverseLerp(300f, 4000f, strike.Distance)) * Mathf.Deg2Rad;
            elevation = Mathf.Lerp(elevation, near, 0.8f);
            strike.Direction = new Vector3(Mathf.Sin(azimuth) * Mathf.Cos(elevation), Mathf.Sin(elevation), Mathf.Cos(azimuth) * Mathf.Cos(elevation));
            Strike(strike);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            uint seed = (uint)System.Environment.TickCount;
            _schedule = new WeatherSchedule(seed, Atmosphere.WeatherPreset.Overcast);
            _random = new WeatherRandom(seed ^ 0xA511E9B3u);
            for (int i = 0; i < MaxPendingThunder; i++)
            {
                _thunderIn[i] = -1f;
            }

            WeatherResources resources = WeatherResources.Load();
            _occlusion = new RainOcclusion();
            _rain = new RainRenderer(transform, resources, _occlusion);
            _leaves = new LeafFallRenderer(transform, resources, _occlusion);
            if (resources.FallingAsh != null)
            {
                _ash = new LeafFallRenderer(transform, resources, _occlusion,
                    resources.FallingAsh, 2f, new Vector2(0.03f, 0.07f), 0.12f, "Falling Ash");
            }
            _smoke = new SmokeSystem(transform, resources);
            _audio = new WeatherAudio(transform, resources);
            WorldEvents.Subscribe(OnWorldReady);
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        private void OnDestroy()
        {
            if (Instance != this)
            {
                return;
            }

            Instance = null;
            WorldEvents.Unsubscribe(OnWorldReady);
            WorldEvents.OriginShifted -= OnOriginShifted;
            _rain?.Dispose();
            _leaves?.Dispose();
            _ash?.Dispose();
            _occlusion?.Dispose();
            _smoke?.Dispose();
            _audio?.Dispose();
            WorldWind.ResetToDefault();
            Shader.SetGlobalVector(EnvironmentShaderIds.Lightning, Vector4.zero);
        }

        private void OnWorldReady(IWorld world)
        {
            _smoke?.SetSeed(world.Seed);
            _occlusion?.Invalidate();
        }

        // The stone has moved under the camera: every measured height is somewhere else now.
        private void OnOriginShifted(Vector3 offset)
        {
            _occlusion?.Invalidate();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (Atmosphere.TryTakeWeatherRequest(out Atmosphere.WeatherPreset preset))
            {
                _schedule.Request(preset);
            }

            _schedule.Advance(deltaTime);
            WeatherLook look = _schedule.Look;

            _wetness = WeatherModel.StepWetness(_wetness, look.Rain, look.DryWetness, deltaTime);
            WorldWetness.Value = _wetness * LandWetness;
            WorldWind.Strength = look.Wind * LandWind;
            WorldWind.Gustiness = look.Gustiness;

            UpdateLightning(deltaTime, look.Storm);
            UpdateShelter(deltaTime);
            _audio.Tick(deltaTime, look.Rain, _shelter);

            Atmosphere.PublishWeather(_schedule.Target, look.Rain, look.Storm, Flash, _audio.ThunderLoudness);
        }

        private void LateUpdate()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            WeatherLook look = _schedule.Look;
            float windHere = WorldWind.SampleStrength(camera.transform.position);
            float leaves = LeafFallRenderer.AmountFor(LandLeaves, look.Rain, windHere);
            float ash = LeafFallRenderer.AmountFor(LandAsh, look.Rain, windHere);
            if (look.Rain > 0.005f || leaves > 0f || ash > 0f)
            {
                _occlusion.Update(camera.transform.position);
            }

            _leaves.Draw(camera, leaves, LeafFallRenderer.WindVelocity(WorldWind.Direction, windHere), Time.deltaTime);
            _ash?.Draw(camera, ash, LeafFallRenderer.WindVelocity(WorldWind.Direction, windHere), Time.deltaTime);

            _rain.Draw(camera, look.Rain, RainRenderer.WindVelocity(WorldWind.Direction, windHere), Time.deltaTime);
            _smoke.Draw(camera, WorldWind.Direction * WorldWind.Strength, Atmosphere.Darkness, look.Rain);
        }

        private void UpdateLightning(float deltaTime, float storm)
        {
            for (int i = 0; i < MaxPendingThunder; i++)
            {
                if (_thunderIn[i] < 0f)
                {
                    continue;
                }

                _thunderIn[i] -= deltaTime;
                if (_thunderIn[i] < 0f)
                {
                    _audio.PlayThunder(_thunderDistance[i], PanToward(_thunderDirection[i]), _random.NextFloat());
                }
            }

            if (_strikeAge >= 0f)
            {
                _strikeAge += deltaTime;
                Flash = LightningModel.Flash(_strike, _strikeAge);
                if (_strikeAge > LightningModel.FlashSeconds)
                {
                    _strikeAge = -1f;
                    Flash = 0f;
                }
            }

            if (storm < LightningModel.MinStorm)
            {
                _untilStrike = float.PositiveInfinity;
                return;
            }

            if (float.IsPositiveInfinity(_untilStrike))
            {
                _untilStrike = LightningModel.NextInterval(storm, _random.NextFloat());
            }

            _untilStrike -= deltaTime;
            if (_untilStrike <= 0f)
            {
                Strike(LightningModel.Create(ref _random, storm));
                _untilStrike = LightningModel.NextInterval(storm, _random.NextFloat());
            }
        }

        private void Strike(LightningStrike strike)
        {
            _strike = strike;
            _strikeAge = 0f;
            Flash = LightningModel.Flash(strike, 0f);
            FlashDirection = strike.Direction;
            Strikes++;

            int slot = 0;
            for (int i = 0; i < MaxPendingThunder; i++)
            {
                if (_thunderIn[i] < 0f)
                {
                    slot = i;
                    break;
                }

                if (_thunderIn[i] > _thunderIn[slot])
                {
                    slot = i;
                }
            }

            _thunderIn[slot] = LightningModel.ThunderDelay(strike.Distance);
            _thunderDistance[slot] = strike.Distance;
            _thunderDirection[slot] = strike.Direction;
        }

        private static float PanToward(Vector3 direction)
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return 0f;
            }

            Vector3 right = camera.transform.right;
            right.y = 0f;
            direction.y = 0f;
            if (right.sqrMagnitude < 1e-4f || direction.sqrMagnitude < 1e-4f)
            {
                return 0f;
            }

            return Vector3.Dot(right.normalized, direction.normalized);
        }

        // A roof right above the eye: a hideout or a gate arch. The rain sounds muffled there
        // (where it does not fall is RainOcclusion's business).
        private void UpdateShelter(float deltaTime)
        {
            Camera camera = Camera.main;
            bool covered = false;
            if (camera != null)
            {
                covered = Physics.Raycast(camera.transform.position, Vector3.up, out RaycastHit hit, ShelterRoofDistance,
                        GameLayers.GroundMask | GameLayers.WallMask, QueryTriggerInteraction.Ignore)
                    && hit.distance > 0.2f;
            }

            _shelter = Mathf.MoveTowards(_shelter, covered ? 1f : 0f, deltaTime * 3f);
        }
    }
}
