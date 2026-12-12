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
        private SkyReflection _reflection;
        private ImageGrade _grade;
        private AtmosphereState _state;
        private FogState _fog;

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

        /// <summary>One line with the numbers that matter, for tuning and for checks without a screenshot.</summary>
        public string Describe()
        {
            CultureInfo ci = CultureInfo.InvariantCulture;
            return string.Format(ci,
                "time={0:F3} paused={1} darkness={2:F2} light={3} intensity={4:F3} elevation={5:F1} fogDistance={6:F4} fogHeight={7:F4} visibility={8:F0} m exposure={9:F2} horizon={10} fogColor={11}",
                _time, _clockPaused, _state.Darkness, _state.MoonIsLight ? "moon" : "sun", _state.LightIntensity,
                Mathf.Asin(Mathf.Clamp(_state.LightDirection.y, -1f, 1f)) * Mathf.Rad2Deg,
                _fog.DistanceDensity, _fog.HeightDensity, _fog.Visibility, _state.Exposure,
                _state.SkyHorizon.ToString("F3"), _state.FogColor.ToString("F3"));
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

            WorldEvents.Subscribe(OnWorldReady);
            WorldEvents.OriginShifted += OnOriginShifted;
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

            if (_skyMaterial != null)
            {
                if (RenderSettings.skybox == _skyMaterial)
                {
                    RenderSettings.skybox = null;
                }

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

        private void CreateSky(EnvironmentResources resources)
        {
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
            _fog = FogModel.Evaluate(_state.FogScale * _fogPreset * FogModel.Drift(_elapsed));

            ApplyLight();
            ApplySkyGlobals();
            ApplyFogGlobals();

            if (refreshAll || Time.unscaledTime >= _nextAmbient)
            {
                _nextAmbient = Time.unscaledTime + AmbientInterval;
                RenderSettings.ambientProbe = SkyAmbient.Compute(_state);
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

        private void ApplyLight()
        {
            if (_light == null)
            {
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
                new Vector4(_fog.SkyLayer, FogModel.BankStrength, 1f / FogModel.BankTileSize, 0f));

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
