using System.Globalization;
using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// The atmosphere of the labyrinth, driven by one clock: the sky with the Beacon, the
    /// sun or moon as the only directional light, ambient light and reflections taken from
    /// the sky, the fog and the final image grade. <see cref="EnvironmentBootstrap"/> creates
    /// one in the Labyrinth scene; it is destroyed with the scene and made again when the
    /// scene is reloaded, so every run starts at foggy dawn.
    ///
    /// Each frame it works out <see cref="DayCycle.Evaluate"/> for the current time, writes
    /// the shader globals of LabyrinthSky.hlsl and LabyrinthFog.hlsl and publishes the state
    /// to <see cref="Atmosphere"/> for gameplay. Ambient light and the reflection cubemap
    /// are refreshed on a slower beat.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    public sealed class AtmosphereSystem : MonoBehaviour
    {
        public const string ObjectName = "Atmosphere";
        public const string LightObjectName = "SunAndMoon";

        /// <summary>The ambient probe is recomputed this often, in seconds.</summary>
        private const float AmbientInterval = 0.25f;

        /// <summary>Seconds a fog preset takes to arrive.</summary>
        private const float FogPresetSeconds = 3f;

        // Shadows of walls 7 to 12 m high in corridors 4 m wide. The overcast keeps them soft
        // and never quite black.
        private const float ShadowStrength = 0.9f;

        // Clouds drift this many units of the sky plane per second (about ten degrees at the
        // zenith per unit), the high layer faster and a little to the side.
        private static readonly Vector2 s_lowCloudDrift = new Vector2(0.016f, 0.006f);
        private static readonly Vector2 s_highCloudDrift = new Vector2(0.021f, 0.013f);
        private const float LowCloudScale = 0.11f;
        private const float HighCloudScale = 0.43f;

        // The Beacon breathes: a slow pulse with a slower swell under it.
        private const float BeaconPulseSeconds = 5.5f;
        private const float BeaconPulseDepth = 0.13f;
        private static readonly Color s_beaconColor = new Color(0.80f, 0.90f, 1.00f);

        // A lightning flash at full brightness: how much it adds to the cloud deck and the fog,
        // the intensity of the directional light it becomes, and the light it adds from the sky.
        private const float FlashSky = 1.6f;
        private const float FlashLight = 2.4f;
        private const float FlashAmbient = 0.9f;
        // The flash takes over the directional light only while it outshines the sun or moon
        // by this much, and lights from at least this high, so its shadows stay short.
        private const float FlashTakeOver = 1.5f;
        private const float FlashMinElevation = 35f;

        [SerializeField, Min(10f)] private float _dayLengthSeconds = DayCycle.DefaultDayLengthSeconds;
        [SerializeField, Range(0f, 1f)] private float _startTime = 0.2f;

        private float _time;
        private float _elapsed;
        private bool _clockPaused;
        private float _fogPreset = 1f;
        private float _fogPresetTarget = 1f;
        private float _nextAmbient;
        private Vector3 _beaconDirection = Vector3.forward;

        private Light _light;
        private Material _skyMaterial;

        // The fixed sky of Glebia (an asset, never destroyed here); null when the
        // resources have none, and the procedural sky then stays in every land.
        private Material _glebiaSkyMaterial;
        private SkyReflection _reflection;
        private ImageGrade _grade;
        private AtmosphereState _state;
        private FogState _fog;
        private WeatherSystem _weather;
        private SphericalHarmonicsL2 _ambient;
        private bool _flashShown;
        private readonly LandFade _land = new LandFade(LandKind.OvergrownWalls);

        /// <summary>The running system, or null.</summary>
        public static AtmosphereSystem Instance { get; private set; }

        /// <summary>True while a system is alive and enabled. The fog pass only draws then.</summary>
        public static bool IsRunning => Instance != null && Instance.isActiveAndEnabled;

        /// <summary>Time of day, 0..1 (0 midnight, 0.5 noon). Setting it jumps there at once.</summary>
        public float TimeOfDay
        {
            get => _time;
            set
            {
                _time = Mathf.Repeat(value, 1f);
                Apply(true);
            }
        }

        /// <summary>Length of a full day in seconds.</summary>
        public float DayLengthSeconds
        {
            get => _dayLengthSeconds;
            set => _dayLengthSeconds = Mathf.Max(10f, value);
        }

        /// <summary>True while the clock stands still. The clouds and the fog keep drifting.</summary>
        public bool ClockPaused
        {
            get => _clockPaused;
            set => _clockPaused = value;
        }

        /// <summary>The sun or moon.</summary>
        public Light Light => _light;

        /// <summary>The state applied this frame.</summary>
        public AtmosphereState State => _state;

        /// <summary>The fog applied this frame.</summary>
        public FogState Fog => _fog;

        /// <summary>The cubemap that wet surfaces reflect.</summary>
        public RenderTexture ReflectionCubemap => _reflection != null ? _reflection.Cubemap : null;

        /// <summary>The atmosphere of the land the player is in, fading after a change of land.</summary>
        public LandFade Land => _land;

        /// <summary>The weather, which lives on the same object.</summary>
        public WeatherSystem Weather => _weather;

        /// <summary>One line with the numbers that matter, for tuning and for checks without a screenshot.</summary>
        public string Describe()
        {
            CultureInfo ci = CultureInfo.InvariantCulture;
            return string.Format(ci,
                "time={0:F3} paused={1} darkness={2:F2} light={3} intensity={4:F3} elevation={5:F1} fogDistance={6:F4} fogHeight={7:F4} visibility={8:F0} m exposure={9:F2} horizon={10} fogColor={11} land={12} landFade={13:F2}",
                _time, _clockPaused, _state.Darkness, _state.MoonIsLight ? "moon" : "sun", _state.LightIntensity,
                Mathf.Asin(Mathf.Clamp(_state.LightDirection.y, -1f, 1f)) * Mathf.Rad2Deg,
                _fog.DistanceDensity, _fog.HeightDensity, _fog.Visibility, _state.Exposure,
                _state.SkyHorizon.ToString("F3"), _state.FogColor.ToString("F3"), _land.Land, _land.Progress);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _time = _startTime;

            EnvironmentResources resources = EnvironmentResources.Load();
            Shader.SetGlobalTexture(EnvironmentShaderIds.Noise, resources.Noise != null ? resources.Noise : Texture2D.grayTexture);

            CreateLight();
            CreateSky(resources);
            _grade = new ImageGrade(transform);
            _weather = gameObject.AddComponent<WeatherSystem>();

            WorldEvents.Subscribe(OnWorldReady);
            WorldEvents.OriginShifted += OnOriginShifted;
            WorldEvents.LandChanged += OnLandChanged;
            Apply(true);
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
            WorldEvents.LandChanged -= OnLandChanged;
            Shader.SetGlobalFloat(EnvironmentShaderIds.Dryness, 0f);

            if (_reflection != null)
            {
                if (RenderSettings.customReflectionTexture == _reflection.Cubemap)
                {
                    RenderSettings.customReflectionTexture = null;
                    RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                }

                _reflection.Dispose();
                _reflection = null;
            }

            if (RenderSettings.skybox == _skyMaterial || RenderSettings.skybox == _glebiaSkyMaterial)
            {
                RenderSettings.skybox = null;
            }

            if (_skyMaterial != null)
            {
                Destroy(_skyMaterial);
            }

            _grade?.Dispose();
            _grade = null;
            Atmosphere.Reset();
        }

        private void Update()
        {
            bool jumped = TakeRequests();

            float delta = Time.deltaTime;
            _elapsed += delta;
            if (!_clockPaused)
            {
                _time = Mathf.Repeat(_time + delta / _dayLengthSeconds, 1f);
            }

            // Fog presets arrive smoothly, in the logarithm so thick and thin take equally long.
            if (!Mathf.Approximately(_fogPreset, _fogPresetTarget))
            {
                float step = delta / FogPresetSeconds * Mathf.Log(FogModel.PresetScale(Atmosphere.FogPreset.Thick) / FogModel.PresetScale(Atmosphere.FogPreset.Thin));
                _fogPreset = Mathf.Exp(Mathf.MoveTowards(Mathf.Log(_fogPreset), Mathf.Log(_fogPresetTarget), step));
            }

            _land.Advance(delta);
            Shader.SetGlobalFloat(EnvironmentShaderIds.Dryness, _land.Current.Dryness);
            if (_weather != null)
            {
                _weather.LandWind = _land.Current.WindScale;
                _weather.LandWetness = _land.Current.WetnessScale;
                _weather.LandLeaves = _land.Current.FallingLeaves;
                _weather.LandAsh = _land.Current.FallingAsh;
            }

            Apply(jumped);
            _reflection?.Tick();
        }

        private bool TakeRequests()
        {
            bool jumped = false;
            if (Atmosphere.TryTakeTimeRequest(out float time))
            {
                _time = time;
                jumped = true;
            }

            if (Atmosphere.TryTakeFogRequest(out Atmosphere.FogPreset preset))
            {
                _fogPresetTarget = FogModel.PresetScale(preset);
            }

            if (Atmosphere.TryTakeClockRequest(out bool paused))
            {
                _clockPaused = paused;
            }

            return jumped;
        }

        // The whole world and the camera have just jumped by the same offset. The picture is the
        // same, but the temporal history (anti-aliasing) belongs to the old place: start it anew.
        private static void OnOriginShifted(Vector3 offset)
        {
            Camera camera = Camera.main;
            if (camera != null && camera.TryGetComponent(out UniversalAdditionalCameraData data))
            {
                data.resetHistory = true;
            }
        }

        private void OnWorldReady(IWorld world)
        {
            Vector3 direction = world.BeaconDirection;
            direction.y = 0f;
            _beaconDirection = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.forward;

            // A new world starts in its land at once; only walking into another one fades.
            _land.Snap(world.Land);
            ApplySky(world.Land);
            if (_weather != null)
            {
                _weather.Bias = LandAtmospheres.Of(world.Land).Weather;
            }
        }

        private void OnLandChanged(LandKind previous, LandKind now)
        {
            _land.MoveTo(now);
            ApplySky(now);
            if (_weather != null)
            {
                _weather.Bias = LandAtmospheres.Of(now).Weather;
            }
        }

        private void CreateLight()
        {
            var lightObject = new GameObject(LightObjectName);
            lightObject.transform.SetParent(transform, false);

            _light = lightObject.AddComponent<Light>();
            _light.type = LightType.Directional;
            _light.shadows = LightShadows.Soft;
            _light.shadowStrength = ShadowStrength;
            _light.useColorTemperature = false;

            RenderSettings.sun = _light;
        }

        // Glebia's sky is not ours (docs/krainy/glebia.md §2): a fixed panorama with a
        // second moon, swapped in whole at the gate while fog and light fade over the
        // usual 20 s. Every other land keeps the procedural sky, unchanged. Ambient
        // light and the reflection cubemap keep following the day cycle either way.
        private void ApplySky(LandKind land)
        {
            Material wanted = land == LandKind.Glebia && _glebiaSkyMaterial != null ? _glebiaSkyMaterial : _skyMaterial;
            if (wanted != null && RenderSettings.skybox != wanted)
            {
                RenderSettings.skybox = wanted;
            }
        }

        private void CreateSky(EnvironmentResources resources)
        {
            _glebiaSkyMaterial = resources.GlebiaSky;
            if (resources.SkyShader != null)
            {
                _skyMaterial = new Material(resources.SkyShader)
                {
                    name = "LabyrinthSky",
                    hideFlags = HideFlags.HideAndDontSave,
                };
                RenderSettings.skybox = _skyMaterial;
            }
            else
            {
                Debug.LogError("[Environment] The shader " + EnvironmentResources.SkyShaderName + " was not found: the sky stays as it is.");
            }

            // The fog is drawn by LabyrinthFogFeature; Unity's own fog would be a second, different one.
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.reflectionIntensity = 1f;

            if (resources.SkyCubeShader != null)
            {
                _reflection = new SkyReflection(resources.SkyCubeShader);
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = _reflection.Cubemap;
            }
            else
            {
                Debug.LogError("[Environment] The shader " + EnvironmentResources.SkyCubeShaderName + " was not found: reflections do not follow the sky.");
            }
        }

        /// <summary>
        /// Works out the state for the current time and applies it. With <paramref name="refreshAll"/>
        /// the ambient probe and all six faces of the reflection are redone at once.
        /// </summary>
        private void Apply(bool refreshAll)
        {
            _state = DayCycle.Evaluate(_time);
            WeatherLook look = _weather != null ? _weather.Look : WeatherModel.LookOf(Atmosphere.WeatherPreset.Overcast);
            WeatherSky.Apply(ref _state, look);
            LandAtmosphere land = _land.Current;
            land.ApplyTo(ref _state);
            _fog = land.Fog(_state.FogScale * FogModel.Drift(_elapsed) * look.Fog, _fogPreset);

            float flash = _weather != null ? _weather.Flash : 0f;
            Vector3 flashDirection = _weather != null ? _weather.FlashDirection : Vector3.up;

            ApplyLight(flash, flashDirection);
            ApplySkyGlobals();
            ApplyFogGlobals();
            Shader.SetGlobalVector(EnvironmentShaderIds.Lightning,
                new Vector4(flashDirection.x, flashDirection.y, flashDirection.z, flash * FlashSky));
            Shader.SetGlobalVector(EnvironmentShaderIds.LightningColor, WeatherSystem.FlashColor);

            bool ambientDue = refreshAll || Time.unscaledTime >= _nextAmbient;
            if (ambientDue)
            {
                _nextAmbient = Time.unscaledTime + AmbientInterval;
                _ambient = SkyAmbient.Compute(_state);
            }

            // The flash lights everything that sees the sky, every frame while it lasts.
            if (flash > 0.0005f)
            {
                SphericalHarmonicsL2 flashProbe = new SphericalHarmonicsL2();
                Color flashColor = WeatherSystem.FlashColor * (flash * FlashAmbient);
                flashProbe.AddAmbientLight(flashColor * 0.35f);
                flashProbe.AddDirectionalLight(flashDirection, flashColor, 0.6f);
                RenderSettings.ambientProbe = _ambient + flashProbe;
                _flashShown = true;
            }
            else if (ambientDue || _flashShown)
            {
                RenderSettings.ambientProbe = _ambient;
                _flashShown = false;
            }

            if (refreshAll)
            {
                _reflection?.RenderAll();
            }

            if (_grade != null)
            {
                _grade.Apply(_state.Exposure, _state.Darkness);
            }

            Atmosphere.Publish(_time, _state.Darkness, _fog.Visibility, _clockPaused);
        }

        private void ApplyLight(float flash, Vector3 flashDirection)
        {
            if (_light == null)
            {
                return;
            }

            // For the instant a lightning flash outshines the sun or moon, it is the light:
            // the walls throw its hard shadows, from high up on the side where it struck.
            float flashIntensity = flash * FlashLight;
            if (flashIntensity > _state.LightIntensity * FlashTakeOver)
            {
                Vector3 from = flashDirection;
                float minY = Mathf.Sin(FlashMinElevation * Mathf.Deg2Rad);
                if (from.y < minY)
                {
                    var flat = new Vector3(from.x, 0f, from.z);
                    flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward;
                    from = flat * Mathf.Sqrt(1f - minY * minY) + Vector3.up * minY;
                }

                _light.transform.rotation = Quaternion.LookRotation(-from, Vector3.up);
                _light.color = WeatherSystem.FlashColor;
                _light.intensity = flashIntensity;
                return;
            }

            // A directional light shines along its forward axis, away from the body it stands for.
            _light.transform.rotation = Quaternion.LookRotation(-_state.LightDirection, Vector3.up);
            _light.color = _state.LightColor;
            _light.intensity = _state.LightIntensity;
        }

        private void ApplySkyGlobals()
        {
            Shader.SetGlobalVector(EnvironmentShaderIds.SkyZenith, _state.SkyZenith);
            Shader.SetGlobalVector(EnvironmentShaderIds.SkyHorizon, _state.SkyHorizon);
            Shader.SetGlobalVector(EnvironmentShaderIds.SkyUpper, _state.SkyUpper);
            Shader.SetGlobalVector(EnvironmentShaderIds.SkyGround, _state.SkyGround);
            Shader.SetGlobalVector(EnvironmentShaderIds.SunGlow, WithAlpha(_state.SunGlow, _state.SunSide));
            Shader.SetGlobalVector(EnvironmentShaderIds.MoonGlow, WithAlpha(_state.MoonGlow, _state.MoonDisc));
            Shader.SetGlobalVector(EnvironmentShaderIds.SunDir, _state.SunDirection);
            Shader.SetGlobalVector(EnvironmentShaderIds.MoonDir, _state.MoonDirection);

            Vector2 low = s_lowCloudDrift * (_elapsed * LowCloudScale);
            Vector2 high = s_highCloudDrift * (_elapsed * HighCloudScale);
            Shader.SetGlobalVector(EnvironmentShaderIds.CloudOffset,
                new Vector4(Mathf.Repeat(low.x, 1f), Mathf.Repeat(low.y, 1f), Mathf.Repeat(high.x, 1f), Mathf.Repeat(high.y, 1f)));
            Shader.SetGlobalVector(EnvironmentShaderIds.CloudParams,
                new Vector4(_state.CloudGaps, _state.Stars, SkyAmbient.ThinCloud, SkyAmbient.ThickCloud));

            float pulse = 1f
                + BeaconPulseDepth * Mathf.Sin(_elapsed * (2f * Mathf.PI / BeaconPulseSeconds))
                + BeaconPulseDepth * 0.4f * Mathf.Sin(_elapsed * (2f * Mathf.PI / (BeaconPulseSeconds * 3.7f)));
            Shader.SetGlobalVector(EnvironmentShaderIds.BeaconDir,
                new Vector4(_beaconDirection.x, 0f, _beaconDirection.z, _state.Beacon * pulse));
            Shader.SetGlobalVector(EnvironmentShaderIds.BeaconColor, s_beaconColor);
        }

        private void ApplyFogGlobals()
        {
            Shader.SetGlobalVector(EnvironmentShaderIds.FogDensity,
                new Vector4(_fog.DistanceDensity, _fog.HeightDensity, _fog.HeightFalloff, 0f));
            Shader.SetGlobalVector(EnvironmentShaderIds.FogShape,
                new Vector4(_fog.SkyLayer, FogModel.BankStrength, 1f / FogModel.BankTileSize, Mathf.Clamp01(_land.Current.FogGroundShade)));

            Vector2 carried = FogModel.Wind * (_elapsed / FogModel.BankTileSize);
            Shader.SetGlobalVector(EnvironmentShaderIds.FogOffset,
                new Vector4(Mathf.Repeat(carried.x, 1f), Mathf.Repeat(carried.y, 1f), 0f, 0f));

            Shader.SetGlobalVector(EnvironmentShaderIds.FogColor, _state.FogColor);
            // Alpha: how tightly the lighter fog gathers around the direction of the light.
            Shader.SetGlobalVector(EnvironmentShaderIds.FogSunColor, WithAlpha(_state.FogLightColor, 4f));
            Shader.SetGlobalVector(EnvironmentShaderIds.FogLightDir, _state.FogLightDirection);
        }

        private static Vector4 WithAlpha(Color color, float alpha)
        {
            return new Vector4(color.r, color.g, color.b, alpha);
        }
    }
}
